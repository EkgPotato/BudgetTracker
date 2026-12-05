using System.ComponentModel.DataAnnotations;
using Finance.Api.Api;
using Finance.Api.Validators;
using Finance.Domain.Enums;
using Microsoft.AspNetCore.Mvc;

namespace Finance.Api.Features.BudgetPlanning;

public sealed record RecurringBillResponse(Guid Id, string Name, decimal Amount, Guid AccountId, Guid CategoryId,
    DateOnly FirstDueOn, BillFrequency Frequency, Guid Version);
public sealed record RecurringBillOccurrenceResponse(Guid BillId, DateOnly DueOn, string Name, decimal Amount,
    Guid AccountId, Guid CategoryId, Guid Version, bool CanPay);
public sealed record RecurringBillsResponse(IReadOnlyList<RecurringBillResponse> Rules,
    IReadOnlyList<RecurringBillOccurrenceResponse> Occurrences);

public sealed record RecurringBillRequest(string Name, decimal Amount, Guid AccountId, Guid CategoryId,
    DateOnly FirstDueOn, BillFrequency Frequency, Guid? Version = null) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!InputLimits.IsValidName(Name) || Amount <= 0 || !InputLimits.IsValidAmount(Amount) ||
            AccountId == Guid.Empty || CategoryId == Guid.Empty || FirstDueOn == default || !Enum.IsDefined(Frequency))
            yield return InputLimits.Error("bill", "RecurringBillInvalid");
    }
}

public sealed record ResolveBillOccurrenceRequest(BillOccurrenceStatus Status, Guid Version, decimal? Amount,
    DateOnly? OccurredOn) : IValidatableObject
{
    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (Version == Guid.Empty || Status is not (BillOccurrenceStatus.Paid or BillOccurrenceStatus.Skipped) ||
            (Status == BillOccurrenceStatus.Paid &&
                (Amount is not decimal amount || amount <= 0 || !InputLimits.IsValidAmount(amount) ||
                    OccurredOn is null || OccurredOn == DateOnly.MinValue)))
            yield return InputLimits.Error("occurrence", "RecurringPaymentInvalid");
    }
}

[Route("api/budget-spaces/{walletId:guid}/recurring-bills")]
public sealed class RecurringBillsController(RecurringBillsService bills) : AuthenticatedController
{
    [HttpGet]
    public async Task<ActionResult<RecurringBillsResponse>> Get(Guid walletId, CancellationToken token)
        => Ok(await bills.ListAsync(UserId, walletId, token));

    [HttpPost]
    public async Task<IActionResult> Create(Guid walletId, RecurringBillRequest request, CancellationToken token)
    {
        await bills.CreateAsync(UserId, walletId, request, token);
        return NoContent();
    }

    [HttpPut("{billId:guid}")]
    public async Task<IActionResult> Update(Guid walletId, Guid billId, RecurringBillRequest request,
        CancellationToken token)
    {
        await bills.UpdateAsync(UserId, walletId, billId, request, token);
        return NoContent();
    }

    [HttpDelete("{billId:guid}")]
    public async Task<IActionResult> End(Guid walletId, Guid billId, Guid version, CancellationToken token)
    {
        await bills.EndAsync(UserId, walletId, billId, version, token);
        return NoContent();
    }

    [HttpPut("{billId:guid}/occurrences/{dueOn}")]
    public async Task<IActionResult> Resolve(Guid walletId, Guid billId, DateOnly dueOn,
        ResolveBillOccurrenceRequest request, CancellationToken token)
    {
        await bills.ResolveAsync(UserId, walletId, billId, dueOn, request, token);
        return NoContent();
    }
}
