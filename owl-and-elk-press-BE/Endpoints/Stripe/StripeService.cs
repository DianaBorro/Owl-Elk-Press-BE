using System.Collections.Generic;
using Amazon.S3;
using Amazon.S3.Model;
using Stripe.Checkout;

namespace owl_and_elk_press_BE.Endpoints;
public record DownloadLink(string Format, string Url);

public record VerifySessionResult(bool Paid, string BookTitle, List<DownloadLink> Downloads);
public interface IStripeService
{
    string CreateCheckoutSession(string priceId);
    Task<VerifySessionResult?> VerifySessionAsync(string sessionId);
}

public class StripeService : IStripeService
{
    public string CreateCheckoutSession(string priceId)
    {
        var options = new SessionCreateOptions
        {
            Mode = "payment",
            SuccessUrl = "https://owlandelkpress.com{CHECKOUT_SESSION_ID}",
            CancelUrl = "https://owlandelkpress.com",
            LineItems = new List<SessionLineItemOptions>
            {
                new SessionLineItemOptions { Price = priceId, Quantity = 1 }
            }
        };

        var service = new SessionService();
        Session session = service.Create(options);
        return session.Url;
    }
    
    public async Task<VerifySessionResult?> VerifySessionAsync(string sessionId)
    {
        // 1. Verify payment with Stripe and expand Product metadata
        var service = new SessionService();
        var options = new SessionGetOptions();
        options.AddExpand("line_items.data.price.product");

        Session session = await service.GetAsync(sessionId, options);

        if (session.PaymentStatus != "paid")
            return new VerifySessionResult(false, "", new List<DownloadLink>());

        var product = session.LineItems.Data.FirstOrDefault()?.Price?.Product;
        if (product == null)
            return null;

        // 2. Connect to Cloudflare R2
        var accountId = Environment.GetEnvironmentVariable("R2_ACCOUNT_ID");
        var accessKey = Environment.GetEnvironmentVariable("R2_ACCESS_KEY_ID");
        var secretKey = Environment.GetEnvironmentVariable("R2_SECRET_ACCESS_KEY");
        var bucketName = Environment.GetEnvironmentVariable("R2_BUCKET_NAME");

        var s3Config = new AmazonS3Config
        {
            ServiceURL = $"https://{accountId}.r2.cloudflarestorage.com"
        };
        using var s3Client = new AmazonS3Client(accessKey, secretKey, s3Config);

        // 3. Generate 15-minute temporary download links for every format found in Metadata
        var downloads = new List<DownloadLink>();
        string[] formatKeys = { "pdf_file", "epub_file" };

        foreach (var key in formatKeys)
        {
            if (product.Metadata.TryGetValue(key, out string filePath) && !string.IsNullOrWhiteSpace(filePath))
            {
                var presignRequest = new GetPreSignedUrlRequest
                {
                    BucketName = bucketName,
                    Key = filePath,
                    Expires = DateTime.UtcNow.AddMinutes(15)
                };

                string url = s3Client.GetPreSignedURL(presignRequest);
                string label = key.Replace("_file", "").ToUpper();

                downloads.Add(new DownloadLink(label, url));
            }
        }

        return new VerifySessionResult(true, product.Name, downloads);
    }
}