namespace Berynx.Domain.Receivables.Policies;

public static class ChequeLifecyclePolicy
{
    public static void RequireValidChequeAction(
        string paymentMethod, string status, string? chequeStatus, string action, string? reason)
    {
        if (paymentMethod is not ("Cheque" or "Post-dated cheque"))
            throw new InvalidOperationException("Cheque actions apply only to Cheque or Post-dated cheque receipts.");
        if (status == "Cancelled")
            throw new InvalidOperationException("Cancelled or bounced cheque receipts cannot be modified.");
        var currentCheque = chequeStatus ?? (paymentMethod == "Post-dated cheque" ? "Held" : "Received");
        switch (action)
        {
            case "Deposit":
                if (status != "Draft" || currentCheque is not ("Held" or "Received"))
                    throw new InvalidOperationException("Only an un-deposited draft cheque can be deposited.");
                break;
            case "Clear":
                if (status != "Draft" || currentCheque != "Deposited")
                    throw new InvalidOperationException("Only a deposited cheque can be cleared and posted.");
                break;
            case "Bounce":
                if (string.IsNullOrWhiteSpace(reason) || reason.Trim().Length > 1000)
                    throw new InvalidOperationException("A bounce reason of 1–1000 characters is required.");
                if (currentCheque == "Bounced")
                    throw new InvalidOperationException("This cheque is already marked bounced.");
                break;
            default:
                throw new InvalidOperationException("Unsupported cheque action.");
        }
    }
}
