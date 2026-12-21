using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.Mvc;
using RestaurantManagement.Api.Authorization;
using RestaurantManagement.Api.Controllers.Common;
using RestaurantManagement.Implementation.Dtos.Payment;
using RestaurantManagement.Implementation.Interfaces.Payment;
using RestaurantManagement.Infrustructure.Common.Constants;
using RestaurantManagement.Infrustructure.Common.Requests;
using RestaurantManagement.Infrustructure.Enums;

namespace RestaurantManagement.Api.Controllers.Payment;

[ApiController]
[Authorize]
[Route("api/v1/payments")]
public class PaymentsController : ApiControllerBase
{
    private readonly IPaymentService _paymentService;

    private const string WebhookSignatureHeader = "X-Arifpay-Signature";
    private const long MaxWebhookBytes = 64 * 1024;

    public PaymentsController(IPaymentService paymentService)
    {
        _paymentService = paymentService;
    }

    /// <summary>
    /// Takes payment for a READY or SERVED bill by CASH (settled immediately, returns change due),
    /// QR_SCAN, PHONE_PUSH, or USSD, and returns the QR payload when applicable.
    /// </summary>
    [HttpPost("initiate")]
    [HttpPost("arifpay/initiate")]
    [Permission(Permissions.PaymentsInitiate)]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<PaymentResponse>), 200)]
    public async Task<IActionResult> InitiatePayment([FromBody] InitiatePaymentRequest request, CancellationToken ct)
    {
        var payment = await _paymentService.InitiatePaymentAsync(request, ct);
        var message = payment.Method == WireFormat.PaymentCash
            ? $"Cash payment accepted. Change due: {payment.ChangeGiven:0.00} ETB."
            : "Payment session initiated.";
        return OkResponse(payment, message);
    }

    /// <summary>
    /// Verifies a transfer receipt with the bank without recording payment, so the
    /// payment sheet can read the transferred amount from the receipt. No state changes.
    /// </summary>
    [HttpPost("receipt/verify")]
    [Permission(Permissions.PaymentsInitiate)]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<ReceiptVerificationResponse>), 200)]
    public async Task<IActionResult> VerifyReceipt([FromBody] ReceiptVerificationRequest request, CancellationToken ct)
        => OkResponse(await _paymentService.VerifyReceiptAsync(request, ct), "Receipt verification checked.");

    /// <summary>
    /// Records a customer Telebirr/CBE transfer made to the restaurant account.
    /// The receipt is verified with the bank and stored on the order for later review.
    /// </summary>
    [HttpPost("record")]
    [Permission(Permissions.PaymentsInitiate)]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<PaymentResponse>), 200)]
    public async Task<IActionResult> RecordDigitalPayment([FromBody] RecordDigitalPaymentRequest request, CancellationToken ct)
    {
        var payment = await _paymentService.RecordDigitalPaymentAsync(request, ct);
        var message = $"{payment.Method} transfer verified with the bank. The receipt is stored on the order.";
        return OkResponse(payment, message);
    }

    /// <summary>
    /// Receives signed asynchronous payment confirmation from ArifPay, marks order PAID, and credits the waiter's tip ledger.
    /// </summary>
    [HttpPost("arifpay/webhook")]
    [AllowAnonymous]
    [EnableRateLimiting("webhook")]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<object>), 200)]
    [RequestSizeLimit(MaxWebhookBytes)]
    public async Task<IActionResult> ArifpayWebhook(CancellationToken ct)
    {
        // Read the body exactly as sent: the HMAC must be checked over these bytes, and the
        // fields acted on are parsed from them after the check.
        using var reader = new StreamReader(Request.Body, System.Text.Encoding.UTF8);
        var body = await reader.ReadToEndAsync(ct);

        var signature = Request.Headers[WebhookSignatureHeader].FirstOrDefault();
        ArifpayWebhookPayload payload;
        if (!string.IsNullOrWhiteSpace(signature))
        {
            payload = new ArifpayWebhookPayload { RawPayload = body, Signature = signature };
        }
        else
        {
            // Older envelope: { "rawPayload": "<signed JSON>", "signature": "<hex HMAC>" }.
            try
            {
                payload = System.Text.Json.JsonSerializer.Deserialize<ArifpayWebhookPayload>(body,
                    new System.Text.Json.JsonSerializerOptions { PropertyNameCaseInsensitive = true })
                    ?? new ArifpayWebhookPayload();
            }
            catch (System.Text.Json.JsonException)
            {
                payload = new ArifpayWebhookPayload();
            }
        }

        await _paymentService.HandleArifpayWebhookAsync(payload, ct);
        return NoContentResponse("Webhook processed successfully.");
    }

    /// <summary>
    /// Polls ArifPay transaction status as a fallback if webhook delivery is delayed, keeping cashier and waiter synchronized.
    /// </summary>
    [HttpGet("{paymentId:guid}/status")]
    [Permission(Permissions.PaymentsView)]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<PaymentStatusResponse>), 200)]
    public async Task<IActionResult> GetPaymentStatus([FromRoute] Guid paymentId, CancellationToken ct)
        => OkResponse(await _paymentService.GetPaymentStatusAsync(paymentId, ct));

    /// <summary>
    /// Voids a pending ArifPay session (RETRACTED). Settled payments must go through the refund endpoint.
    /// </summary>
    [HttpPost("{paymentId:guid}/retract")]
    [Permission(Permissions.PaymentsRetract)]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<PaymentResponse>), 200)]
    public async Task<IActionResult> RetractPayment([FromRoute] Guid paymentId, CancellationToken ct)
        => OkResponse(await _paymentService.RetractPaymentAsync(paymentId, ct), "Payment session retracted successfully.");

    /// <summary>
    /// Refunds a settled payment when the customer returns served food; reverses an unpaid-out tip.
    /// </summary>
    [HttpPost("{paymentId:guid}/refund")]
    [Permission(Permissions.PaymentsRetract)]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<PaymentResponse>), 200)]
    public async Task<IActionResult> RefundPayment([FromRoute] Guid paymentId, CancellationToken ct)
        => OkResponse(await _paymentService.RefundPaymentAsync(paymentId, ct), "Payment refunded successfully.");

    /// <summary>
    /// Moves a settled payment from a served order to another READY/SERVED order; the original payment
    /// is marked TRANSFERRED and the destination receives a new settled record.
    /// </summary>
    [HttpPost("{paymentId:guid}/transfer")]
    [Permission(Permissions.PaymentsRetract)]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<PaymentResponse>), 200)]
    public async Task<IActionResult> TransferPayment(
        [FromRoute] Guid paymentId,
        [FromBody] TransferPaymentRequest request,
        CancellationToken ct)
        => OkResponse(await _paymentService.TransferPaymentAsync(paymentId, request, ct), "Payment transferred successfully.");

    /// <summary>
    /// Allows waiters to view their verified tips earned per shift and settlement status on their mobile app.
    /// </summary>
    [HttpGet("tips/my-ledger")]
    [Permission(Permissions.TipsView)]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.PagedResponse<TipLedgerItemResponse>), 200)]
    public async Task<IActionResult> GetMyTipLedger([FromQuery] PagedRequest request, CancellationToken ct)
        => PagedOkResponse(await _paymentService.GetMyTipLedgerAsync(request, ct));

    /// <summary>Lists every payment record for cashier history and reporting.</summary>
    [HttpGet]
    [Permission(Permissions.PaymentsView)]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.PagedResponse<PaymentListItemResponse>), 200)]
    public async Task<IActionResult> GetPayments([FromQuery] PaymentListRequest request, CancellationToken ct)
        => PagedOkResponse(await _paymentService.GetPaymentsAsync(request, ct));

    /// <summary>Lists the tip ledger for every waiter so managers can settle payouts.</summary>
    [HttpGet("tips")]
    [Permission(Permissions.TipsViewAll)]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.PagedResponse<TipLedgerEntryResponse>), 200)]
    public async Task<IActionResult> GetTipLedger([FromQuery] PagedRequest request, CancellationToken ct)
        => PagedOkResponse(await _paymentService.GetTipLedgerAsync(request, ct));

    /// <summary>Marks all unsettled tips for a waiter as paid out.</summary>
    [HttpPost("tips/payout")]
    [Permission(Permissions.PaymentsRetract)]
    [ProducesResponseType(typeof(Infrustructure.Common.Responses.ApiResponse<object>), 200)]
    public async Task<IActionResult> PayoutTips([FromBody] TipPayoutRequest request, CancellationToken ct)
    {
        var count = await _paymentService.PayoutTipsAsync(request.WaiterId, ct);
        return OkResponse<object>(new { count }, count == 0
            ? "No unsettled tips for this waiter."
            : $"{count} tip record(s) marked as paid out.");
    }
}
