using System.Globalization;
using NoMorePaper.Contracts.Deadlines;
using NoMorePaper.Web.Client.Accessibility;

namespace NoMorePaper.Web.Client.Deadlines;

// "Frist hinzufügen" when a recognized deadline of the same kind and day exists already (Stitch 20, state "Diese Frist gibt es schon?").
public sealed partial class DocumentDeadlines
{
    private const string SimilarBox = "dl-doc-similar";

    private DeadlineFormValues? _pendingAdd;
    private DeadlineDto? _similar;

    private string SimilarText => L["DlSimilarText", SimilarSentence(_similar!)].Value;

    private string SimilarSentence(DeadlineDto deadline) =>
        $"{DeadlineSentence.For(deadline, L[DeadlineSentence.KindKey(deadline.Kind)].Value, CultureInfo.CurrentCulture)}, {deadline.DueDate.ToString("d", CultureInfo.CurrentCulture)}";

    private Task AddAsync(DeadlineFormValues values)
    {
        if (_busy)
        {
            return Task.CompletedTask;
        }

        if (DeadlineDuplicates.Similar(_items, values) is { } similar && DeadlineDuplicates.Identical(_items, values) is null)
        {
            // Ask first; the form keeps what was entered, the answer decides.
            (_similar, _pendingAdd) = (similar, values);
            Logger.DocumentDeadlineSimilarAsked();
            return Task.CompletedTask;
        }

        return CreateAsync(values);
    }

    private async Task AddAnywayAsync()
    {
        // While another call runs the question stays, so the answer is not lost silently.
        if (_pendingAdd is not { } values || _busy)
        {
            return;
        }

        // The question stays (busy) during the call, so focus stays on the button that was pressed.
        await CreateAsync(values);
        (_similar, _pendingAdd) = (null, null);
    }

    private void BackToForm()
    {
        (_similar, _pendingAdd) = (null, null);
        _focus.On("dl-doc-new-date");
    }
}
