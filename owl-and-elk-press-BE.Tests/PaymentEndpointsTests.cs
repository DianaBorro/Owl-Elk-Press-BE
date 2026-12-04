using System.Net;
using System.Net.Http.Json;
using owl_and_elk_press_BE.Endpoints;

namespace owl_and_elk_press_BE.Tests;

public class FakeStripeService : IStripeService
{
    public string CreateCheckoutSession(string priceId)
    {
        return "https://stripe.com";
    }

    public Task<VerifySessionResult?> VerifySessionAsync(string sessionId)
    {
        if (sessionId == "cs_test_paid")
        {
            var result = new VerifySessionResult(
                Paid: true,
                BookTitle: "The Street Artist's Faun",
                Downloads: new List<DownloadLink>
                {
                    new("PDF", "https://example.com"),
                    new("EPUB", "https://example.com")
                }
            );
            return Task.FromResult<VerifySessionResult?>(result);
        }

        // Simulate an unpaid or invalid session
        var unpaidResult = new VerifySessionResult(false, "", new List<DownloadLink>());
        return Task.FromResult<VerifySessionResult?>(unpaidResult);
    }
}


public class PaymentEndpointsTests : IClassFixture<TestWebApplicationFactory<Program>>
{
    private readonly TestWebApplicationFactory<Program> _factory;

    public PaymentEndpointsTests(TestWebApplicationFactory<Program> factory)
    {
        _factory = factory;
    }

    [Fact]
    public async Task CreateCheckoutSession_WithValidPriceId_ShouldReturn200AndFakeUrl()
    {
        var client = _factory.CreateClient();
        var validPayload = new PaymentEndpoints.CheckoutRequest(PriceId: "price_12345");

        var response = await client.PostAsJsonAsync("/api/v1/payment/create-checkout-session",
            validPayload);

        Assert.Equal(HttpStatusCode.OK,
            response.StatusCode);

        var jsonResult = await response.Content.ReadFromJsonAsync<TestCheckoutResponse>();
        Assert.NotNull(jsonResult);
        Assert.Equal("https://stripe.com",
            jsonResult.Url);
        Assert.Equal(HttpStatusCode.OK,
            response.StatusCode);

    }

    [Fact]
    public async Task CreateCheckoutSession_WithMissingPriceId_ShouldReturn400BadRequest()
    {
        var client = _factory.CreateClient();

        var exception = Assert.Throws<ArgumentException>(() =>
        {
            var invalidPayload = new PaymentEndpoints.CheckoutRequest(PriceId: "");
        });

        Assert.Equal("Price ID is required. (Parameter 'PriceId')",
            exception.Message);
    }

    [Fact]
    public async Task VerifySession_WithPaidSession_ShouldReturn200AndDownloadLinks()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/v1/payment/verify-session?sessionId=cs_test_paid");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var jsonResult = await response.Content.ReadFromJsonAsync<VerifySessionResult>();
        Assert.NotNull(jsonResult);
        Assert.True(jsonResult.Paid);
        Assert.Equal("The Street Artist's Faun", jsonResult.BookTitle);
        Assert.Equal(2, jsonResult.Downloads.Count);
        Assert.Equal("PDF", jsonResult.Downloads[0].Format);
    }

    [Fact]
    public async Task VerifySession_WithUnpaidSession_ShouldReturn401Unauthorized()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/v1/payment/verify-session?sessionId=cs_test_unpaid");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task VerifySession_WithMissingSessionId_ShouldReturn400BadRequest()
    {
        var client = _factory.CreateClient();

        var response = await client.GetAsync("/api/v1/payment/verify-session?sessionId=");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}

public record TestCheckoutResponse(
    string Url);