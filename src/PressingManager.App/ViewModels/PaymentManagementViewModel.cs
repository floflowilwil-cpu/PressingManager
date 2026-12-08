using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using PressingManager.App.Localization;
using PressingManager.Core.Common;
using PressingManager.Core.DTOs;
using PressingManager.Core.Enums;
using PressingManager.Core.Interfaces;
using PressingManager.Infrastructure.Services;

namespace PressingManager.App.ViewModels;

public sealed record PaymentHistoryItem(
    int Id,
    int OrderId,
    decimal Amount,
    DateTime PaidAtUtc,
    DateTime PaidAtLocal,
    PaymentMethod Method,
    string MethodLabel,
    string? Reference,
    PaymentStatus Status,
    string StatusLabel,
    string? CancelReason)
{
    public bool IsValid => Status == PaymentStatus.Valid;
}

public sealed record PaymentMethodOption(PaymentMethod Value, string Label)
{
    public override string ToString() => Label;
}

public partial class PaymentManagementViewModel : ObservableObject
{
    private readonly IPaymentService _payments;
    private readonly ICashService _cash;
    private readonly IExpenseService _expenses;
    private readonly IOrderBillingInfoProvider _orderBilling;
    private readonly ICurrentUserContext _session;
    private readonly IOrderService? _orders;
    private readonly IEmailNotificationService? _emailService;
    private readonly IMobileMoneyGateway? _mobileMoney;
    private readonly ICustomerService? _customers;

    private IReadOnlyList<PaymentDto> _loadedPayments = Array.Empty<PaymentDto>();
    private string? _ussdConfirmedReference;
    private string? _loadedOrderCustomerEmail;

    public PaymentManagementViewModel(
        IPaymentService payments,
        ICashService cash,
        IExpenseService expenses,
        IOrderBillingInfoProvider orderBilling,
        ICurrentUserContext session,
        IOrderService? orders = null,
        IEmailNotificationService? emailService = null,
        IMobileMoneyGateway? mobileMoney = null,
        ICustomerService? customers = null)
    {
        _payments = payments ?? throw new ArgumentNullException(nameof(payments));
        _cash = cash ?? throw new ArgumentNullException(nameof(cash));
        _expenses = expenses ?? throw new ArgumentNullException(nameof(expenses));
        _orderBilling = orderBilling ?? throw new ArgumentNullException(nameof(orderBilling));
        _session = session ?? throw new ArgumentNullException(nameof(session));
        _orders = orders;
        _emailService = emailService;
        _mobileMoney = mobileMoney;
        _customers = customers;

        _expenseMethods = BuildExpenseMethods();
        Loc.Instance.LanguageChanged += OnLanguageChanged;
    }

    public ObservableCollection<PaymentHistoryItem> OrderPayments { get; } = new();

    public ObservableCollection<ExpenseDto> RecentExpenses { get; } = new();

    [ObservableProperty]
    private IReadOnlyList<PaymentMethodOption> _expenseMethods;

    [ObservableProperty]
    private string _orderIdText = string.Empty;

    [ObservableProperty]
    private int? _loadedOrderId;

    [ObservableProperty]
    private string _orderNumber = "-";

    [ObservableProperty]
    private string _customerName = "-";

    [ObservableProperty]
    private decimal _orderTotal;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOrderFees), nameof(HasOrderDiscount))]
    private decimal _orderSubtotal;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOrderDiscount))]
    private decimal _orderDiscount;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasOrderFees))]
    private decimal _orderFees;

    /// <summary>Frais (dont livraison) ajoutés au prix des services : affichés pour que le total encaissé soit lisible.</summary>
    public bool HasOrderFees => OrderFees > 0m;

    public bool HasOrderDiscount => OrderDiscount > 0m;

    [ObservableProperty]
    private decimal _remainingBalance;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PaymentHistoryHint), nameof(HasPaymentHistoryHint))]
    private bool _isOrderLoaded;

    /// <summary>Explique pourquoi la table « Historique » est vide (aucune commande chargée, ou aucun paiement).</summary>
    public string PaymentHistoryHint => !IsOrderLoaded
        ? Loc.Instance["Pay_History_LoadHint"]
        : OrderPayments.Count == 0
            ? Loc.Instance["Pay_History_Empty"]
            : string.Empty;

    public bool HasPaymentHistoryHint => PaymentHistoryHint.Length > 0;

    [ObservableProperty]
    [NotifyPropertyChangedFor(
        nameof(IsCashSelected),
        nameof(IsMtnSelected),
        nameof(IsOrangeSelected),
        nameof(IsOtherSelected),
        nameof(IsMobileMoneySelected))]
    private PaymentMethod _selectedMethod = PaymentMethod.Cash;

    [ObservableProperty]
    private string _paymentAmountText = string.Empty;

    [ObservableProperty]
    private string _transactionReference = string.Empty;

    [ObservableProperty]
    private string _payerPhone = string.Empty;

    [ObservableProperty]
    private string _payerEmail = string.Empty;

    [ObservableProperty]
    private string _cancelReason = string.Empty;

    [ObservableProperty]
    private PaymentHistoryItem? _selectedPayment;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLatestReceipt), nameof(LatestReceiptSummary))]
    private PaymentReceiptDto? _latestReceipt;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsCashSessionOpen), nameof(CashStatusLabel))]
    private CashSessionDto? _currentCashSession;

    [ObservableProperty]
    private string _openingAmountText = "0";

    [ObservableProperty]
    private string _countedAmountText = string.Empty;

    [ObservableProperty]
    private string _closeComment = string.Empty;

    [ObservableProperty]
    private string _expenseCategory = string.Empty;

    [ObservableProperty]
    private string _expenseAmountText = string.Empty;

    [ObservableProperty]
    private PaymentMethod _expenseMethod = PaymentMethod.Cash;

    [ObservableProperty]
    private string _expenseComment = string.Empty;

    [ObservableProperty]
    private string? _message;

    [ObservableProperty]
    private bool _isError;

    [ObservableProperty]
    private bool _isBusy;

    public bool IsCashSelected => SelectedMethod == PaymentMethod.Cash;

    public bool IsMtnSelected => SelectedMethod == PaymentMethod.MtnMobileMoney;

    public bool IsOrangeSelected => SelectedMethod == PaymentMethod.OrangeMoney;

    public bool IsOtherSelected => SelectedMethod == PaymentMethod.Other;

    public bool IsMobileMoneySelected => PaymentRules.RequiresReference(SelectedMethod);

    public string MobileMoneyModeLabel => _mobileMoney?.IsLiveMode == true
        ? Loc.Instance["Pay_UssdModeLive"]
        : Loc.Instance["Pay_UssdModeSim"];

    /// <summary>Ouvre l'invite USSD MTN/Orange cote vue pour confirmer un paiement sur le telephone.</summary>
    public Func<MobileMoneyChargeRequest, Task<MobileMoneyChargeResult?>>? RequestMobileMoneyConfirmation { get; set; }

    public bool IsCashSessionOpen => CurrentCashSession is { Status: CashSessionStatus.Open };

    public string CashStatusLabel => IsCashSessionOpen
        ? Loc.Instance.Format(
            "Pay_CashOpenStatus",
            CurrentCashSession!.Id,
            CurrentCashSession.OpeningAmount.ToString("N2", Loc.Instance.Culture))
        : Loc.Instance["Pay_CashClosedStatus"];

    public bool HasLatestReceipt => LatestReceipt is not null;

    public string LatestReceiptSummary => LatestReceipt is null
        ? string.Empty
        : Loc.Instance.Format(
            "Pay_LatestReceiptSummary",
            LatestReceipt.ReceiptNumber,
            LatestReceipt.AmountPaid.ToString("N2", Loc.Instance.Culture),
            Loc.Instance.PaymentMethod(LatestReceipt.Method));

    /// <summary>Declenche l'ouverture de la fenetre de confirmation et d'impression du recu.</summary>
    public event EventHandler<PaymentReceiptDto>? ReceiptReady;

    partial void OnSelectedMethodChanged(PaymentMethod value) => _ussdConfirmedReference = null;

    partial void OnPaymentAmountTextChanged(string value) => _ussdConfirmedReference = null;

    [RelayCommand]
    private void SelectMethod(PaymentMethod method) => SelectedMethod = method;

    [RelayCommand]
    private Task LoadAsync() => RunAsync(async () =>
    {
        OnPropertyChanged(nameof(MobileMoneyModeLabel));
        CurrentCashSession = await _cash.GetCurrentAsync();
        await RefreshExpensesAsync();
    }, successKey: null);

    [RelayCommand]
    private Task TriggerMobileMoneyAsync() => RunAsync(async () =>
    {
        _ = RequireLoadedOrderId();
        if (!IsMobileMoneySelected)
        {
            throw new InvalidOperationException(Loc.Instance["Pay_Err_SelectMomoFirst"]);
        }

        var amount = ParsePositiveAmount(PaymentAmountText, "Pay_Field_PaymentAmount");
        var result = await ExecuteUssdPromptAsync(amount);
        if (result is null || !result.Success || string.IsNullOrWhiteSpace(result.OperatorReference))
        {
            throw new InvalidOperationException(result?.StatusMessage ?? Loc.Instance["Pay_UssdCancelled"]);
        }

        _ussdConfirmedReference = result.OperatorReference;
        TransactionReference = result.OperatorReference;
        Message = result.IsSimulated
            ? Loc.Instance.Format("Pay_UssdSimConfirmed", result.OperatorReference)
            : Loc.Instance.Format("Pay_UssdLiveConfirmed", result.OperatorReference);
    }, successKey: null);

    [RelayCommand]
    private Task LoadOrderAsync() => RunAsync(async () =>
    {
        var input = (OrderIdText ?? string.Empty).Trim();
        var numericCandidate = input.StartsWith('#') ? input[1..] : input;
        int orderId;

        if (int.TryParse(numericCandidate, out var parsedId) && parsedId > 0)
        {
            orderId = parsedId;
        }
        else if (_orders is not null && input.Length > 0)
        {
            var found = await _orders.GetByNumberAsync(input)
                ?? throw new InvalidOperationException(Loc.Instance.Format("Pay_Err_OrderNumberNotFound", input));

            orderId = found.Id;
            OrderIdText = orderId.ToString(CultureInfo.InvariantCulture);
        }
        else
        {
            throw new InvalidOperationException(Loc.Instance["Pay_Err_InvalidOrderId"]);
        }

        await LoadOrderAndPrefillAsync(orderId);
    }, successKey: null);

    /// <summary>Charge directement une commande (utilise lors du clic sur Encaisser depuis l'onglet Commandes).</summary>
    public Task LoadOrderByIdAsync(int orderId, PaymentMethod? preferredMethod = null) => RunAsync(async () =>
    {
        Message = null;
        OnPropertyChanged(nameof(MobileMoneyModeLabel));
        OrderIdText = orderId.ToString(CultureInfo.InvariantCulture);
        CurrentCashSession = await _cash.GetCurrentAsync();
        await RefreshExpensesAsync();
        await LoadOrderAndPrefillAsync(orderId);

        if (preferredMethod is { } method)
        {
            SelectedMethod = method;
        }
    }, successKey: null);

    private async Task LoadOrderAndPrefillAsync(int orderId)
    {
        await RefreshOrderAsync(orderId);
        PaymentAmountText = RemainingBalance > 0m
            ? RemainingBalance.ToString("0.##", CultureInfo.CurrentCulture)
            : string.Empty;
    }

    [RelayCommand]
    private Task RegisterPaymentAsync() => RunAsync(async () =>
    {
        var orderId = RequireLoadedOrderId();
        var amount = ParsePositiveAmount(PaymentAmountText, "Pay_Field_PaymentAmount");
        var userId = _session.CurrentUser?.Id ?? 0;
        var recipientEmail = (PayerEmail ?? string.Empty).Trim();

        // Si MTN/Orange est choisi et n'a pas encore ete confirme par USSD, declencher l'invite telephone.
        if (IsMobileMoneySelected)
        {
            var typedRef = (TransactionReference ?? string.Empty).Trim();
            var alreadyConfirmedViaUssd = !string.IsNullOrWhiteSpace(_ussdConfirmedReference)
                && string.Equals(typedRef, _ussdConfirmedReference, StringComparison.Ordinal);

            if (!alreadyConfirmedViaUssd)
            {
                var ussdResult = await ExecuteUssdPromptAsync(amount);
                if (ussdResult is null || !ussdResult.Success || string.IsNullOrWhiteSpace(ussdResult.OperatorReference))
                {
                    throw new InvalidOperationException(ussdResult?.StatusMessage ?? Loc.Instance["Pay_UssdCancelled"]);
                }

                _ussdConfirmedReference = ussdResult.OperatorReference;
                if (!ussdResult.IsSimulated || typedRef.Length == 0)
                {
                    TransactionReference = ussdResult.OperatorReference;
                }
            }
        }

        var created = await _payments.RegisterAsync(new RegisterPaymentDto(
            orderId,
            amount,
            SelectedMethod,
            userId,
            IsMobileMoneySelected ? TransactionReference : null));

        _ussdConfirmedReference = null;
        TransactionReference = string.Empty;

        if (!string.IsNullOrWhiteSpace(recipientEmail) && string.IsNullOrWhiteSpace(_loadedOrderCustomerEmail))
        {
            await TryPersistOrderCustomerEmailAsync(recipientEmail);
        }

        await RefreshOrderAsync(orderId);

        if (string.IsNullOrWhiteSpace(PayerEmail) && !string.IsNullOrWhiteSpace(recipientEmail))
        {
            PayerEmail = recipientEmail;
        }

        PaymentAmountText = RemainingBalance > 0m
            ? RemainingBalance.ToString("0.##", CultureInfo.CurrentCulture)
            : string.Empty;

        var receipt = BuildReceiptFromDto(created);
        LatestReceipt = receipt;

        var message = Loc.Instance["Pay_Msg_PaymentSaved"];
        if (_emailService is not null && !string.IsNullOrWhiteSpace(recipientEmail))
        {
            var pdfBytes = PaymentReceiptPdfBuilder.BuildReceiptPdfBytes(receipt, Loc.Instance.IsEnglish);
            var delivery = await _emailService.SendPaymentReceiptAsync(
                recipientEmail,
                receipt,
                pdfBytes,
                Loc.Instance.IsEnglish);

            message += " " + FormatReceiptEmailNote(recipientEmail, delivery);
        }

        Message = message;
        ReceiptReady?.Invoke(this, receipt);
    }, successKey: null);

    private async Task<MobileMoneyChargeResult?> ExecuteUssdPromptAsync(decimal amount)
    {
        var phone = (PayerPhone ?? string.Empty).Trim();
        if (phone.Length == 0)
        {
            throw new InvalidOperationException(Loc.Instance["Pay_Err_PhoneRequired"]);
        }

        if (InputRules.ValidatePhone(phone, "Le numéro de téléphone") is { } phoneError)
        {
            throw new InvalidOperationException(phoneError);
        }

        _mobileMoney?.NormalizeCameroonPhone(phone);

        var request = new MobileMoneyChargeRequest(
            SelectedMethod,
            phone,
            amount,
            OrderNumber,
            $"Pressing Manager - {OrderNumber}");

        if (RequestMobileMoneyConfirmation is not null)
        {
            return await RequestMobileMoneyConfirmation(request);
        }

        return _mobileMoney is null ? null : await _mobileMoney.RequestPaymentAsync(request);
    }

    private static string FormatReceiptEmailNote(string email, EmailDeliveryResult delivery)
    {
        if (delivery.SentViaSmtp)
        {
            return Loc.Instance.Format("Pay_ReceiptEmailSent", email);
        }

        if (delivery.SavedLocally && delivery.LocalFilePath is { } path)
        {
            return Loc.Instance.Format("Pay_ReceiptEmailSaved", Path.GetFileName(path));
        }

        return Loc.Instance.Format("Pay_ReceiptEmailWarn", delivery.ErrorMessage ?? "Erreur SMTP");
    }

    private async Task TryPersistOrderCustomerEmailAsync(string email)
    {
        if (_customers is null || _orders is null || !_session.HasPermission(Permission.ManageCustomers))
        {
            return;
        }

        try
        {
            var orderDetails = await _orders.GetByNumberAsync(OrderNumber);
            if (orderDetails is null)
            {
                return;
            }

            var customer = await _customers.GetByIdAsync(orderDetails.CustomerId);
            if (customer is null || !string.IsNullOrWhiteSpace(customer.Email))
            {
                return;
            }

            await _customers.UpdateAsync(new UpdateCustomerDto(
                customer.Id,
                customer.FullName,
                customer.Phone,
                customer.Address,
                customer.Notes,
                email));
        }
        catch (Exception ex) when (ex is BusinessRuleException or PermissionDeniedException)
        {
            // N'interrompt pas l'encaissement si l'e-mail ne peut pas etre persiste sur la fiche client.
        }
    }

    [RelayCommand]
    private void OpenLatestReceipt()
    {
        if (LatestReceipt is not null)
        {
            ReceiptReady?.Invoke(this, LatestReceipt);
        }
    }

    [RelayCommand]
    private void OpenSelectedPaymentReceipt()
    {
        if (SelectedPayment is null)
        {
            IsError = true;
            Message = Loc.Instance["Pay_Err_SelectValidPayment"];
            return;
        }

        if (!SelectedPayment.IsValid)
        {
            IsError = true;
            Message = Loc.Instance["Pay_Err_ReceiptOnlyForValid"];
            return;
        }

        var dto = new PaymentDto(
            SelectedPayment.Id,
            SelectedPayment.OrderId,
            SelectedPayment.Amount,
            SelectedPayment.PaidAtUtc,
            SelectedPayment.Method,
            SelectedPayment.Reference,
            SelectedPayment.Status,
            _session.CurrentUser?.Id ?? 0,
            null,
            SelectedPayment.CancelReason,
            null,
            null);

        var receipt = BuildReceiptFromDto(dto);
        LatestReceipt = receipt;
        ReceiptReady?.Invoke(this, receipt);
    }

    [RelayCommand]
    private Task CancelSelectedPaymentAsync() => RunAsync(async () =>
    {
        var payment = RequireSelectedPayment();
        var userId = _session.CurrentUser?.Id ?? 0;

        await _payments.CancelAsync(new CancelPaymentDto(payment.Id, CancelReason, userId));
        CancelReason = string.Empty;
        await RefreshOrderAsync(payment.OrderId);
    }, "Pay_Msg_PaymentCancelled");

    [RelayCommand]
    private Task RefundSelectedPaymentAsync() => RunAsync(async () =>
    {
        var payment = RequireSelectedPayment();
        var userId = _session.CurrentUser?.Id ?? 0;

        await _payments.RefundAsync(new CancelPaymentDto(payment.Id, CancelReason, userId));
        CancelReason = string.Empty;
        await RefreshOrderAsync(payment.OrderId);
    }, "Pay_Msg_PaymentRefunded");

    [RelayCommand]
    private Task OpenCashSessionAsync() => RunAsync(async () =>
    {
        var openingAmount = ParseNonNegativeAmount(OpeningAmountText, "Pay_Field_OpeningAmount");
        var userId = _session.CurrentUser?.Id ?? 0;
        CurrentCashSession = await _cash.OpenAsync(new OpenCashSessionDto(openingAmount, userId));
    }, "Pay_Msg_CashOpened");

    [RelayCommand]
    private Task CloseCashSessionAsync() => RunAsync(async () =>
    {
        if (CurrentCashSession is null || CurrentCashSession.Status != CashSessionStatus.Open)
        {
            throw new InvalidOperationException(Loc.Instance["Pay_Err_NoOpenCash"]);
        }

        var counted = ParseNonNegativeAmount(CountedAmountText, "Pay_Field_CountedAmount");
        var userId = _session.CurrentUser?.Id ?? 0;

        var closed = await _cash.CloseAsync(new CloseCashSessionDto(
            CurrentCashSession.Id,
            counted,
            userId,
            CloseComment));

        CurrentCashSession = null;
        CountedAmountText = string.Empty;
        CloseComment = string.Empty;
        Message = Loc.Instance.Format(
            "Pay_Msg_CashClosed",
            (closed.ExpectedAmount ?? 0m).ToString("N2", Loc.Instance.Culture),
            (closed.Discrepancy ?? 0m).ToString("N2", Loc.Instance.Culture));
    }, successKey: null);

    [RelayCommand]
    private Task CreateExpenseAsync() => RunAsync(async () =>
    {
        var amount = ParsePositiveAmount(ExpenseAmountText, "Pay_Field_ExpenseAmount");
        var userId = _session.CurrentUser?.Id ?? 0;

        await _expenses.CreateAsync(new CreateExpenseDto(
            DateTime.UtcNow,
            ExpenseCategory,
            amount,
            ExpenseMethod,
            userId,
            ExpenseComment));

        ExpenseCategory = string.Empty;
        ExpenseAmountText = string.Empty;
        ExpenseComment = string.Empty;
        await RefreshExpensesAsync();
    }, "Pay_Msg_ExpenseSaved");

    private PaymentReceiptDto BuildReceiptFromDto(PaymentDto payment)
    {
        var totalPaid = OrderPayments
            .Where(p => p.IsValid)
            .Sum(p => p.Amount);

        var cashierName = _session.CurrentUser?.FullName ?? Loc.Instance["Pay_DefaultCashier"];
        return PaymentReceiptGenerator.BuildReceipt(
            payment,
            OrderNumber,
            CustomerName,
            OrderTotal,
            totalPaid,
            cashierName);
    }

    private async Task RefreshOrderAsync(int orderId)
    {
        var order = await _orderBilling.GetOrderBillingInfoAsync(orderId)
            ?? throw new InvalidOperationException(Loc.Instance.Format("Pay_Err_OrderNotFound", orderId));

        _loadedPayments = await _payments.GetByOrderAsync(orderId);
        var balance = await _payments.GetBalanceAsync(orderId);

        LoadedOrderId = order.OrderId;
        OrderNumber = string.IsNullOrWhiteSpace(order.OrderNumber) ? $"CMD-{order.OrderId:D4}" : order.OrderNumber;
        CustomerName = string.IsNullOrWhiteSpace(order.CustomerName) ? Loc.Instance["Pay_DefaultCustomer"] : order.CustomerName;
        PayerPhone = order.CustomerPhone ?? string.Empty;
        _loadedOrderCustomerEmail = order.CustomerEmail;
        PayerEmail = order.CustomerEmail ?? string.Empty;
        _ussdConfirmedReference = null;
        OrderTotal = order.TotalAmount;
        OrderSubtotal = order.Subtotal;
        OrderDiscount = order.Discount;
        OrderFees = order.Fees;
        RemainingBalance = balance;
        IsOrderLoaded = true;

        RebuildPaymentRows(SelectedPayment?.Id);
    }

    private void RebuildPaymentRows(int? keepSelectionId)
    {
        OrderPayments.Clear();
        foreach (var p in _loadedPayments)
        {
            OrderPayments.Add(new PaymentHistoryItem(
                p.Id,
                p.OrderId,
                p.Amount,
                p.PaidAt,
                p.PaidAt.ToLocalTime(),
                p.Method,
                Loc.Instance.PaymentMethod(p.Method),
                p.Reference,
                p.Status,
                Loc.Instance.PaymentStatus(p.Status),
                p.CancelReason));
        }

        SelectedPayment = OrderPayments.FirstOrDefault(p => p.Id == keepSelectionId);

        OnPropertyChanged(nameof(PaymentHistoryHint));
        OnPropertyChanged(nameof(HasPaymentHistoryHint));
    }

    private static List<PaymentMethodOption> BuildExpenseMethods() =>
        Enum.GetValues<PaymentMethod>()
            .Select(m => new PaymentMethodOption(m, Loc.Instance.PaymentMethod(m)))
            .ToList();

    private void OnLanguageChanged(object? sender, EventArgs e)
    {
        ExpenseMethods = BuildExpenseMethods();
        OnPropertyChanged(nameof(ExpenseMethod));
        OnPropertyChanged(nameof(CashStatusLabel));
        OnPropertyChanged(nameof(PaymentHistoryHint));
        OnPropertyChanged(nameof(LatestReceiptSummary));
        OnPropertyChanged(nameof(MobileMoneyModeLabel));
        RebuildPaymentRows(SelectedPayment?.Id);

        if (IsOrderLoaded && CustomerName is "Client" or "Customer")
        {
            CustomerName = Loc.Instance["Pay_DefaultCustomer"];
        }
    }

    public void RefreshLanguage()
{
    OnLanguageChanged(this, EventArgs.Empty);
}

    private async Task RefreshExpensesAsync()
    {
        var now = DateTime.UtcNow;
        var list = await _expenses.SearchAsync(now.AddDays(-30), now.AddDays(1));
        RecentExpenses.Clear();
        foreach (var e in list)
        {
            RecentExpenses.Add(e);
        }
    }

    private int RequireLoadedOrderId() =>
        LoadedOrderId ?? throw new InvalidOperationException(Loc.Instance["Pay_Err_LoadOrderFirst"]);

    private PaymentHistoryItem RequireSelectedPayment() =>
        SelectedPayment ?? throw new InvalidOperationException(Loc.Instance["Pay_Err_SelectPaymentFirst"]);

    private static decimal ParsePositiveAmount(string text, string fieldKey)
    {
        var value = ParseNonNegativeAmount(text, fieldKey);
        if (value <= 0m)
        {
            throw new InvalidOperationException(Loc.Instance.Format("Pay_Err_PositiveAmount", Loc.Instance[fieldKey]));
        }

        return value;
    }

    private static decimal ParseNonNegativeAmount(string text, string fieldKey)
    {
        var normalized = (text ?? string.Empty).Trim().Replace(',', '.');
        if (!decimal.TryParse(normalized, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) || value < 0m)
        {
            throw new InvalidOperationException(Loc.Instance.Format("Pay_Err_ValidAmount", Loc.Instance[fieldKey]));
        }

        return value;
    }

    private async Task RunAsync(Func<Task> action, string? successKey)
    {
        if (IsBusy)
        {
            return;
        }

        IsBusy = true;
        try
        {
            await action();
            IsError = false;
            if (successKey is not null)
            {
                Message = Loc.Instance[successKey];
            }
        }
        catch (Exception ex) when (ex is BusinessRuleException or PermissionDeniedException or InvalidOperationException)
        {
            IsError = true;
            Message = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }
}
