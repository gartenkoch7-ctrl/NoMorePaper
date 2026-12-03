using NoMorePaper.Contracts.Supply;

namespace NoMorePaper.Web.Client.Readings;

public sealed partial class HaSourceCard
{
    private async Task SaveAsync()
    {
        if (_busy)
        {
            return;
        }

        if (await StoreAsync())
        {
            await AnnounceAsync(L["HaSaved"]);
            _focus.On("ha-address");
        }
    }

    // Checks the two fields, stores them and loads the source again. Used by "Speichern" and, when something changed,
    // by "Verbindung testen", so the test always runs against what the person sees.
    private async Task<bool> StoreAsync()
    {
        _error?.Clear();
        _status?.Clear();
        _asking = false;
        _addressInvalid = !Uri.TryCreate(_address.Trim(), UriKind.Absolute, out var address)
            || address.Scheme is not ("http" or "https");
        _tokenInvalid = string.IsNullOrWhiteSpace(_token) && _source?.HasToken != true;
        if (_addressInvalid || _tokenInvalid)
        {
            await ShowErrorAsync(L["ErrorPrefix", _addressInvalid ? L["HaErrorAddress"] : L["HaErrorToken"]]);
            _focus.On(_addressInvalid ? "ha-address" : "ha-token");
            return false;
        }

        _busy = true;
        var tokenChanged = !string.IsNullOrWhiteSpace(_token);
        var result = await Api.SaveAsync(new HaSourceSaveDto(_address.Trim(), tokenChanged ? _token.Trim() : null));
        if (!result.IsSuccess)
        {
            _busy = false;
            Logger.HaCallFailed("save");
            _addressInvalid = result.Field == HomeAssistantApi.AddressField;
            _tokenInvalid = result.Field == HomeAssistantApi.TokenField;
            await ShowErrorAsync(L["ErrorPrefix", result.Error ?? L["ErrorUnreachable"]]);
            _focus.On(_tokenInvalid ? "ha-token" : "ha-address");
            return false;
        }

        Logger.HaSourceSaved(tokenChanged);
        _token = string.Empty;
        await LoadAsync();
        _busy = false;
        return true;
    }

    private async Task TestAsync()
    {
        if (_busy)
        {
            return;
        }

        var unsaved = !string.IsNullOrWhiteSpace(_token) || _source?.Address != _address.Trim();
        if (unsaved && !await StoreAsync())
        {
            return;
        }

        _error?.Clear();
        _busy = true;
        var result = await Api.TestAsync();
        _busy = false;
        if (!result.IsSuccess || result.Value is null)
        {
            Logger.HaCallFailed("test");
            await ShowErrorAsync(L["ErrorPrefix", result.Error ?? L["ErrorUnreachable"]]);
            _focus.On("ha-test");
            return;
        }

        var test = result.Value;
        Logger.HaTested(test.Connection, test.Sensors.Length);
        _connection = test.Connection;
        _sensors = test.Sensors;
        // A pick that the new list no longer offers must not be stored unseen.
        foreach (var gone in _choices.Where(choice => choice.Value.Length > 0 && !test.Sensors.Contains(choice.Value)).Select(choice => choice.Key).ToList())
        {
            _choices.Remove(gone);
        }

        if (_source is not null)
        {
            var statuses = test.Mappings.ToDictionary(item => item.ContractId, item => item.Status);
            _source = _source with
            {
                Mappings = [.. _source.Mappings.Select(mapping =>
                    statuses.TryGetValue(mapping.ContractId, out var status) ? mapping with { Status = status } : mapping)],
            };
        }

        var word = L[ReadingLabels.SensorStatusKey(test.Connection)].Value;
        await AnnounceAsync(test.Connection == HaSensorStatusDto.Connected
            ? L["HaTestedConnected", word, test.Sensors.Length]
            : L["HaTestedFailed", word]);
    }

    private async Task AssignAsync(HaMappingDto mapping)
    {
        if (_busy)
        {
            return;
        }

        _error?.Clear();
        var picked = Chosen(mapping);
        var chosen = string.IsNullOrEmpty(picked) ? null : picked;
        if (chosen == mapping.Sensor)
        {
            // Nothing to store: said instead of a silent click, and no request.
            await AnnounceAsync(L["HaSensorUnchanged"]);
            return;
        }

        _busy = true;
        var result = await Api.SetMappingAsync(mapping.ContractId, chosen);
        if (!result.IsSuccess)
        {
            Logger.HaCallFailed("mapping");
            await ShowErrorAsync(L["ErrorPrefix", result.Error ?? L["ErrorUnreachable"]]);
            // The select is built again so it shows what is stored.
            _choices.Remove(mapping.ContractId);
            await LoadAsync();
            _selectVersion++;
            _busy = false;
            _focus.On(SensorId(mapping.ContractId));
            return;
        }

        _choices.Remove(mapping.ContractId);
        Logger.HaSensorAssigned(chosen is not null);
        if (_source is not null)
        {
            _source = _source with
            {
                Mappings = [.. _source.Mappings.Select(item => item.ContractId == mapping.ContractId
                    ? item with { Sensor = chosen, Status = HaSensorStatusDto.NotChecked, CheckedAt = null }
                    : item)],
            };
        }

        _busy = false;
        await AnnounceAsync(chosen is null ? L["HaSensorRemoved"] : L["HaSensorAssigned", chosen]);
    }

    private void AskDisconnect()
    {
        if (!_busy)
        {
            _asking = true;
        }
    }

    private void CancelDisconnect()
    {
        _asking = false;
        _focus.On("ha-disconnect");
    }

    private async Task DisconnectAsync()
    {
        if (_busy)
        {
            return;
        }

        _busy = true;
        var result = await Api.DisconnectAsync();
        _asking = false;
        if (!result.IsSuccess)
        {
            _busy = false;
            Logger.HaCallFailed("disconnect");
            await ShowErrorAsync(L["ErrorPrefix", result.Error ?? L["ErrorUnreachable"]]);
            _focus.On("ha-disconnect");
            return;
        }

        Logger.HaSourceDisconnected();
        _connection = null;
        _choices.Clear();
        _sensors = [];
        _token = string.Empty;
        await LoadAsync();
        _busy = false;
        await AnnounceAsync(L["HaDisconnected"]);
        _focus.On("ha-address");
    }
}
