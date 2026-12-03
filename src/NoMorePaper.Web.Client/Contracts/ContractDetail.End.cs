using NoMorePaper.Contracts.Contracts;

namespace NoMorePaper.Web.Client.Contracts;

/// <summary>Ending the contract and entering its cancellation date as a deadline.</summary>
public sealed partial class ContractDetail
{
    private void StartEnd()
    {
        _ending = true;
        _editing = false;
        _lastDay = DateOnly.FromDateTime(Clock.GetLocalNow().DateTime);
    }

    private void StopEnd()
    {
        _ending = false;
        _focus.On(ContractFocus.EndAction);
    }

    private async Task EndAsync()
    {
        if (_lastDay is not { } day)
        {
            // Said and focused, so an empty date is not a silent click.
            _focus.On("ct-end-day");
            if (_error is not null)
            {
                await _error.Announce(L["CtEndDayMissing"].Value);
            }

            return;
        }

        var ended = await RunAsync(() => Api.EndAsync(Id, day), "CtEndedNote", ContractFocus.Heading, Logger.ContractEnded, "end");

        // A refusal keeps the question open only while the contract can still be ended (it may have been ended or
        // handed over meanwhile); then focus stays in it, on the date, instead of jumping to the heading.
        _ending = !ended && _ending && Contract is { State: ContractStateDto.Active, CanEdit: true };
        if (_ending && _loadError is null)
        {
            _focus.On("ct-end-day");
        }
    }

    private async Task SetDeadlineAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        _error?.Clear();
        var result = await Api.SetCancellationDeadlineAsync(Id);
        if (result.IsSuccess)
        {
            Logger.ContractCancellationDeadlineSet();
        }
        else
        {
            Logger.ContractActionFailed("deadline");
        }

        await LoadAsync();
        _busy = false;
        await Report(result.Error, "CtDeadlineNote", result.IsSuccess ? ContractFocus.DeadlineNote : ContractFocus.DeadlineAction);
    }
}
