namespace Berynx.Domain.Accounting;

public static class M12MappingCodes
{
    public const string BadDebtsNoGstAdjustment = "BadDebtsNoGstAdjustment";
    public const string Receivables = "Receivables";
    public const string Revenue = "Revenue";
    public const string OutputCgst = "OutputCgst";
    public const string OutputSgst = "OutputSgst";
    public const string OutputIgst = "OutputIgst";
    public const string RoundOff = "RoundOff";
    public const string ReceiptCash = "ReceiptCash";
    public const string ReceiptBank = "ReceiptBank";
    public const string ReceiptUpi = "ReceiptUpi";
    public const string ReceiptCheque = "ReceiptCheque";
    public const string ReceiptAdjustment = "ReceiptAdjustment";
    public const string TdsReceivable = "TdsReceivable";
    public const string TdsPayable = "TdsPayable";
    public const string TcsPayable = "TcsPayable";
    public const string BankCharges = "BankCharges";
    public const string CustomerAdvances = "CustomerAdvances";
    public const string Purchases = "Purchases";
    public const string Payables = "Payables";
    public const string InputCgst = "InputCgst";
    public const string InputSgst = "InputSgst";
    public const string InputIgst = "InputIgst";

    public static readonly string[] All =
    [
        Receivables, Revenue, OutputCgst, OutputSgst, OutputIgst, RoundOff,
        ReceiptCash, ReceiptBank, ReceiptUpi, ReceiptCheque, ReceiptAdjustment,
        TdsReceivable, TdsPayable, TcsPayable, BankCharges, CustomerAdvances, BadDebtsNoGstAdjustment,
        Purchases, Payables, InputCgst, InputSgst, InputIgst
    ];
}
