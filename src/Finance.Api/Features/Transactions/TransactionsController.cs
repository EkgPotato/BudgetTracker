using Finance.Api.Auth;
using Finance.Api.Errors;
using Finance.Api.Features.BudgetSpaces;
using Finance.Api.Features.Transfers;
using Microsoft.AspNetCore.Mvc;

namespace Finance.Api.Features.Transactions;

[Route(AuthenticatedRoutes.Transactions)]
public sealed class TransactionsController(TransactionsService transactions, BudgetSpaceAccess access) : AuthenticatedController
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<TransactionResponse>>> GetTransactions([FromQuery] Guid? budgetSpaceId,
        CancellationToken token)
    {
        await access.EnsureReadableAsync(UserId, budgetSpaceId, token);
        return Ok(await transactions.GetTransactionResponsesAsync(UserId, budgetSpaceId, null, token));
    }

    [HttpGet("page")]
    public async Task<ActionResult<TransactionPageResponse>> GetTransactionPage([FromQuery] TransactionPageQuery query,
        CancellationToken token)
    {
        await access.EnsureReadableAsync(UserId, query.BudgetSpaceId, token);
        return Ok(await transactions.GetTransactionPageAsync(UserId, query, token));
    }

    [HttpPost]
    public async Task<ActionResult<TransactionResponse>> CreateTransaction(TransactionRequest request, CancellationToken token)
    {
        var transaction = await transactions.CreateTransactionAsync(UserId, request, token);
        return transaction is null ? NotFound() : Created($"/api/transactions/{transaction.Id}", TransactionResponse.FromTransaction(transaction));
    }

    [HttpGet("{transactionId:guid}/transfer-copy")]
    public async Task<ActionResult<TransferCopyResponse>> GetTransferCopy(Guid transactionId, CancellationToken token)
    {
        var copy = await transactions.GetTransferCopyAsync(UserId, transactionId, token);
        return copy is null ? NotFound() : Ok(copy);
    }

    [HttpPut("{transactionId:guid}")]
    public async Task<ActionResult<TransactionResponse>> UpdateTransaction(Guid transactionId, TransactionRequest request,
        CancellationToken token)
    {
        if (request.Version is null)
            throw new ApiProblemException(StatusCodes.Status400BadRequest, "TransactionVersionRequired");
        var transaction = await transactions.UpdateTransactionAsync(UserId, transactionId, request, token);
        return transaction is null ? NotFound() : Ok(TransactionResponse.FromTransaction(transaction));
    }

    [HttpDelete("{transactionId:guid}")]
    public async Task<IActionResult> DeleteTransaction(Guid transactionId, [FromQuery] Guid? version,
        CancellationToken token)
    {
        if (version is not Guid expectedVersion)
            throw new ApiProblemException(StatusCodes.Status400BadRequest, "TransactionVersionRequired");
        return await transactions.DeleteTransactionAsync(UserId, transactionId, expectedVersion, token) ? NoContent() : NotFound();
    }
}
