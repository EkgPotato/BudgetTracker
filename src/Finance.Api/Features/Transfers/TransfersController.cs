using Finance.Api.Api;
using Microsoft.AspNetCore.Mvc;

namespace Finance.Api.Features.Transfers;

[Route("api")]
public sealed class TransfersController(TransfersService transfers) : AuthenticatedController
{
    [HttpGet("transfer-accounts")]
    public async Task<ActionResult<IReadOnlyList<TransferAccountResponse>>> GetTransferAccounts(CancellationToken token)
        => Ok(await transfers.GetTransferAccountsAsync(UserId, token));

    [HttpPost("transfers")]
    public async Task<ActionResult<TransferResponse>> CreateTransfer(TransferRequest request, CancellationToken token)
    {
        var transfer = await transfers.CreateTransferAsync(UserId, request, token);
        if (transfer is null) return NotFound();

        var response = new TransferResponse(transfer.Id, transfer.SourceAccountId, transfer.DestinationAccountId,
            transfer.Amount, transfer.OccurredOn, transfer.Description);
        return Created($"/api/transfers/{transfer.Id}", response);
    }
}
