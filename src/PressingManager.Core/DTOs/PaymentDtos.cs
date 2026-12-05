using PressingManager.Core.Enums;

namespace PressingManager.Core.DTOs;

/// <summary>
/// Informations minimales d'une commande necessaires au module paiement (fournies par le module commandes).
/// </summary>
public sealed record OrderBillingInfoDto(
    int OrderId,
    decimal TotalAmount,
    bool IsCancelled,
    string? OrderNumber = null,
    string? CustomerName = null,
    string? CustomerPhone = null,
    string? CustomerEmail = null,
    decimal Subtotal = 0m,
    decimal Discount = 0m,
    decimal Fees = 0m);

/// <summary>
/// Demande d'enregistrement d'un paiement client.
/// ReceivedByUserId est fourni par l'appelant (utilisateur connecte).
/// </summary>
public sealed record RegisterPaymentDto(
    int OrderId,
    decimal Amount,
    PaymentMethod Method,
    int ReceivedByUserId,
    string? Reference = null);

/// <summary>
/// Demande d'annulation ou de remboursement d'un paiement (motif obligatoire).
/// La verification du role (Admin ou Gerant) est exigee cote service/authentification.
/// </summary>
public sealed record CancelPaymentDto(
    int PaymentId,
    string Reason,
    int CancelledByUserId);

public sealed record PaymentDto(
    int Id,
    int OrderId,
    decimal Amount,
    DateTime PaidAt,
    PaymentMethod Method,
    string? Reference,
    PaymentStatus Status,
    int ReceivedByUserId,
    int? CashSessionId,
    string? CancelReason,
    int? CancelledByUserId,
    DateTime? CancelledAt);

/// <summary>Donnees completes d'un recu genere apres validation d'un paiement.</summary>
public sealed record PaymentReceiptDto(
    string ReceiptNumber,
    int PaymentId,
    int OrderId,
    string OrderNumber,
    string CustomerName,
    decimal OrderTotal,
    decimal AmountPaid,
    decimal TotalPaidOnOrder,
    decimal RemainingBalance,
    PaymentMethod Method,
    string MethodLabel,
    string? Reference,
    DateTime PaidAt,
    string CashierName)
{
    public bool IsFullyPaid => RemainingBalance <= 0m;
}
