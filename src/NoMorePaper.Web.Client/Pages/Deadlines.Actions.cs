using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Web.Client.Deadlines;
using NoMorePaper.Web.Client.Documents;

namespace NoMorePaper.Web.Client.Pages;

// The actions of the deadlines page: what an entry asks for, the call, the reload and where focus goes.
public sealed partial class Deadlines
{
    // While a call runs nothing else changes: its reload decides where focus goes, and a form opened or closed
    // meanwhile would lose it. The buttons say so meanwhile (aria-disabled, focus stays where it is).
    private Task OnActionAsync(DeadlineDto deadline, DeadlineAction action)
    {
        if (_busy)
        {
            return Task.CompletedTask;
        }

        switch (action)
        {
            case DeadlineAction.Confirm:
                return RunAsync(deadline, DeadlineFocus.ConfirmAction, () => Api.ConfirmAsync(deadline.Id), "DlConfirmedNote", () => Logger.DeadlineConfirmed());
            case DeadlineAction.Dismiss:
                // The question stays (and keeps focus) until the reload decides where focus goes.
                return RunAsync(deadline, DeadlineFocus.DismissAction, () => Api.DismissAsync(deadline.Id), "DlDismissedNote", () => Logger.DeadlineDismissed());
            case DeadlineAction.MarkDone:
                return RunAsync(deadline, DeadlineFocus.DoneAction, () => Api.DoneAsync(deadline.Id), "DlDoneNote", () => Logger.DeadlineMarkedDone());
            case DeadlineAction.Reopen:
                return RunAsync(deadline, DeadlineFocus.ReopenAction, () => Api.ReopenAsync(deadline.Id), "DlReopenedNote", () => Logger.DeadlineReopened());
            case DeadlineAction.AskDismiss:
                // The question takes focus itself (its heading), so the screen reader reads it.
                _asking = deadline.Id;
                break;
            case DeadlineAction.CancelDismiss:
                _asking = null;
                _focus.On(DeadlineFocus.Button(DeadlineFocus.DismissAction, deadline.Id));
                break;
            case DeadlineAction.Edit:
                _asking = _asking == deadline.Id ? null : _asking;
                _editing.Add(deadline.Id);
                break;
            case DeadlineAction.CancelEdit:
                _editing.Remove(deadline.Id);
                _focus.On(DeadlineFocus.Button(DeadlineFocus.EditAction, deadline.Id));
                break;
        }

        return Task.CompletedTask;
    }

    // Saving counts as confirming; the entry may move to another group, so focus follows it.
    private Task SaveAsync(DeadlineDto deadline, DeadlineFormValues values) => RunAsync(
        deadline,
        DeadlineFocus.EditAction,
        () => Api.ChangeAsync(deadline.Id, values.ToChange()),
        "DlChangedNote",
        () => Logger.DeadlineChanged(values.Kind),
        followEntry: true);

    // One action at a time. An error of an earlier action must not stay next to the result of this one.
    private async Task RunAsync(
        DeadlineDto deadline, string action, Func<Task<ApiResult<bool>>> call, string noteKey, Action log, bool followEntry = false)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        _error?.Clear();
        _status?.Clear();
        try
        {
            var former = DeadlineFocus.Locate(_groups, _showDone, deadline.Id);
            var result = await call();
            if (result.IsSuccess)
            {
                log();
                await ReloadAfterAsync(deadline, former, followEntry, keepForm: false);
                await AnnounceAsync(L[noteKey].Value);
                return;
            }

            // Either way the list is loaded again: the deadline may be gone (404) or changed elsewhere (409).
            // A refused change keeps its form with what was typed, unless the document changed meanwhile.
            if (result.IsConflict)
            {
                Logger.DeadlineChangedMeanwhile(action);
            }
            else
            {
                Logger.DeadlineActionFailed(action);
            }

            await ReloadAfterAsync(deadline, former, followEntry: true, keepForm: !result.IsConflict);
            await ErrorAsync(_loadError is null ? L["ErrorPrefix", result.Error!].Value : null);
        }
        finally
        {
            _busy = false;
        }
    }

    // A form or the question stays open only on an entry that is still open and in the same group: one that moved
    // is drawn anew, which would bring back the old values and take focus.
    private async Task ReloadAfterAsync(
        DeadlineDto deadline, (DeadlineGroup Group, int Index)? former, bool followEntry, bool keepForm)
    {
        if (!keepForm)
        {
            _editing.Remove(deadline.Id);
        }

        if (_asking == deadline.Id)
        {
            _asking = null;
        }

        var before = _groups;
        await LoadAsync();
        bool Stays(Guid id) =>
            DeadlineFocus.Locate(_groups, showDone: false, id)?.Group is { } now && now == DeadlineFocus.Locate(before, showDone: false, id)?.Group;
        _editing.RemoveWhere(id => !Stays(id));
        if (_asking is { } asking && !Stays(asking))
        {
            _asking = null;
        }

        _focus.On(_loadError is null && _editing.Contains(deadline.Id)
            ? DeadlineFocus.Form(deadline.Id) + "-save"
            : DeadlineFocus.AfterAction(_groups, _showDone, deadline.Id, former, followEntry, _loadError is not null));
    }
}
