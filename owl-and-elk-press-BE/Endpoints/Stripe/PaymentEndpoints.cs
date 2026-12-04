using Amazon.S3;
using Amazon.S3.Model;
using Microsoft.AspNetCore.Mvc;
using Stripe.Checkout;

namespace owl_and_elk_press_BE.Endpoints;

public static class PaymentEndpoints
{
    public static void MapPaymentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/v1/payment");
        group.MapPost("/create-checkout-session",
                (CheckoutRequest request,
                    IStripeService stripeService) =>
                {
                    string checkoutUrl = stripeService.CreateCheckoutSession(request.PriceId);
                    return Results.Ok(new
                    {
                        url = checkoutUrl
                    });
                })
            .RequireCors("AllowFrontend");
        group.MapGet("/verify-session", async ([FromQuery] string sessionId, IStripeService stripeService) =>
        {
            if (string.IsNullOrWhiteSpace(sessionId))
                return Results.BadRequest("Missing session ID.");

            var result = await stripeService.VerifySessionAsync(sessionId);

            if (result == null || !result.Paid)
                return Results.Unauthorized();

            return Results.Ok(result);
        }).RequireCors("AllowFrontend");
    }

    public record CheckoutRequest(
        string PriceId)
    {
        public string PriceId { get; init; } = !string.IsNullOrEmpty(PriceId)
            ? PriceId
            : throw new ArgumentException("Price ID is required.",
                nameof(PriceId));
    }
}