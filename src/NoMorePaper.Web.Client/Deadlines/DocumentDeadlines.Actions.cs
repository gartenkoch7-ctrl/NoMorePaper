using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Web.Client.Accessibility;
using NoMorePaper.Web.Client.Documents;

namespace NoMorePaper.Web.Client.Deadlines;

// The actions of the document section: what an entry asks for, the call, the reload and where focus goes.
public sealed partial class DocumentDeadlines
{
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
                return RunAsync(deadline, DeadlineFocus.DismissAction, () => Api.DismissAsync(deadline.Id), "DlDismissedNote", () => Logger.DeadlineDismissed());
            case DeadlineAction.MarkDone:
                return RunAsync(deadline, DeadlineFocus.DoneAction, () => Api.DoneAsync(deadline.Id), "DlDoneNote", () => Logger.DeadlineMarkedDone());
            case DeadlineAction.Reopen:
                return RunAsync(deadline, DeadlineFocus.ReopenAction, () => Api.ReopenAsync(deadline.Id), "DlReopenedNote", () => Logger.DeadlineReopened());
            case DeadlineAction.AskDismiss:
                _editing = _editing == deadline.Id ? null : _editing;
                _asking = deadline.Id;
                break;
            case DeadlineAction.CancelDismiss:
                _asking = null;
                _focus.On(DeadlineFocus.Button(DeadlineFocus.DismissAction, deadline.Id));
                break;
            case DeadlineAction.Edit:
                _asking = null;
                _editing = deadline.Id;
                break;
            case DeadlineAction.CancelEdit:
                _editing = null;
                _focus.On(DeadlineFocus.Button(DeadlineFocus.EditAction, deadline.Id));
                break;
        }

        return Task.CompletedTask;
    }

    private Task SaveAsync(DeadlineDto deadline, DeadlineFormValues values) => RunAsync(
        deadline, DeadlineFocus.EditAction, () => Api.ChangeAsync(deadline.Id, values.ToChange()), "DlChangedNote",
        () => Logger.DeadlineChanged(values.Kind));

    private async Task CreateAsync(DeadlineFormValues values)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        _actionError = null;
        _status?.Clear();
        try
        {
            // The server confirms exactly what was recognized instead of adding a second one: say that.
            var confirmed = DeadlineDuplicates.Identical(_items, values) is not null;
            var result = await Api.AddAsync(DocumentId, values.ToCreate());
            if (result.IsSuccess)
            {
                if (confirmed)
                {
                    Logger.DocumentDeadlineConfirmedAsRecognized();
                }
                else
                {
                    Logger.DocumentDeadlineAdded(values.Kind);
                }

                _adding = false;
                await LoadAsync();
                var shown = result.Value is { } added && _items.Any(item => item.Id == added.Id);
                _focus.On(_loadError is not null ? Retry : shown ? DeadlineFocus.Entry(result.Value!.Id) : AddButton);
                if (_loadError is null)
                {
                    await Announce(_status, L[confirmed ? "DlAddedConfirmedNote" : "DlAddedNote"].Value);
                }

                return;
            }

            Logger.DocumentDeadlineAddFailed(result.IsConflict);
            if (result.IsConflict)
            {
                // The document changed meanwhile: the form goes, the list is current again.
                _adding = false;
                await LoadAsync();
                _focus.On(_loadError is null ? AddButton : Retry);
            }
            else
            {
                // The question (where focus was) goes with the call: the form's save button takes it back.
                _focus.On("dl-doc-new-save");
            }

            _actionError = _loadError is null ? L["ErrorPrefix", result.Error!].Value : null;
        }
        finally
        {
            _busy = false;
        }
    }

    // One call at a time. A refused change keeps its form with what was typed, unless the document changed meanwhile.
    private async Task RunAsync(DeadlineDto deadline, string action, Func<Task<ApiResult<bool>>> call, string noteKey, Action log)
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        _actionError = null;
        _status?.Clear();
        try
        {
            var former = _items.ToList().FindIndex(item => item.Id == deadline.Id);
            var result = await call();
            if (result.IsSuccess)
            {
                log();
                CloseFormsOf(deadline.Id);
                await LoadAsync();
                _focus.On(FocusAfter(deadline.Id, former));
                await Announce(_status, L[noteKey].Value);
                return;
            }

            if (result.IsConflict)
            {
                Logger.DeadlineChangedMeanwhile(action);
                CloseFormsOf(deadline.Id);
            }
            else
            {
                Logger.DeadlineActionFailed(action);
            }

            await LoadAsync();
            _focus.On(FocusAfter(deadline.Id, former));
            _actionError = _loadError is null ? L["ErrorPrefix", result.Error!].Value : null;
        }
        finally
        {
            _busy = false;
        }
    }

    private void CloseFormsOf(Guid id)
    {
        _editing = _editing == id ? null : _editing;
        _asking = _asking == id ? null : _asking;
    }

    // The entry itself while it is shown; a dismissed one hands focus to the entry now at its place.
    private string FocusAfter(Guid id, int former)
    {
        if (_loadError is not null)
        {
            return Retry;
        }

        if (_editing == id)
        {
            return DeadlineFocus.Form(id) + "-save";
        }

        if (_items.Any(item => item.Id == id))
        {
            return DeadlineFocus.Entry(id);
        }

        if (_items.Count > 0)
        {
            return DeadlineFocus.Entry(_items[Math.Clamp(former, 0, _items.Count - 1)].Id);
        }

        return CanAdd ? AddButton : Heading;
    }

    private static async Task Announce(LiveRegion? region, string? message)
    {
        if (region is not null && message is not null)
        {
            await region.Announce(message);
        }
    }
}
