using System.ComponentModel.DataAnnotations;
using BusTicket.Application.Abstractions;
using BusTicket.Application.Common.Errors;
using Microsoft.Extensions.Options;
using BusTicket.Contracts.Common;

namespace BusTicket.Infrastructure.Payments;

public sealed class FakePaymentGatewayOptions
{
    public const string SectionName = "Payments";

    /// <summary>Artificial latency of every call, so the pending window is visible in a demo (0 in tests).</summary>
    [Range(0, 60_000)]
    public int SimulatedDelayMilliseconds { get; set; } = 800;
}

/// <summary>
/// Payment simulator (PLAN.md §6.3). The outcome depends only on the token; there are no card numbers
/// and the token is never stored or logged.
/// <list type="bullet">
/// <item><c>tok_success</c> → charged;</item>
/// <item><c>tok_declined</c> → declined (<c>payment_declined</c>);</item>
/// <item><c>tok_insufficient_funds</c> → declined (<c>payment_insufficient_funds</c>);</item>
/// <item><c>tok_gateway_error</c> → the gateway fails (exception);</item>
/// <item>anything else → declined.</item>
/// </list>
/// Refunds always succeed.
/// </summary>
public sealed class FakePaymentGateway(IOptions<FakePaymentGatewayOptions> options) : IPaymentGateway
{
    public const string SuccessToken = "tok_success";
    public const string DeclinedToken = "tok_declined";
    public const string InsufficientFundsToken = "tok_insufficient_funds";
    public const string GatewayErrorToken = "tok_gateway_error";

    public async Task<ChargeResult> ChargeAsync(ChargeRequest request, CancellationToken cancellationToken)
    {
        await SimulateLatencyAsync(cancellationToken);

        return request.PaymentToken switch
        {
            SuccessToken => ChargeResult.Success($"fake_ch_{Guid.NewGuid():N}"),
            InsufficientFundsToken => ChargeResult.Declined(ErrorCodes.PaymentInsufficientFunds),
            GatewayErrorToken => throw new PaymentGatewayException("Simulated payment gateway failure."),
            _ => ChargeResult.Declined(ErrorCodes.PaymentDeclined),
        };
    }

    public async Task<RefundResult> RefundAsync(RefundRequest request, CancellationToken cancellationToken)
    {
        await SimulateLatencyAsync(cancellationToken);
        return new RefundResult(true, $"fake_re_{Guid.NewGuid():N}");
    }

    private Task SimulateLatencyAsync(CancellationToken cancellationToken) =>
        options.Value.SimulatedDelayMilliseconds > 0
            ? Task.Delay(options.Value.SimulatedDelayMilliseconds, cancellationToken)
            : Task.CompletedTask;
}
