using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Core.Gear.Custom;
using FFXIGearOptimizer.Core.GearSets;
using FFXIGearOptimizer.Core.Missions;

namespace FFXIGearOptimizer.Core.PlayerConfig;

public enum CustomItemValidationResult { Ok, NameEmpty, NameTaken, NameIsShipped, ValueNotWhole }

public record CustomItemValidation(CustomItemValidationResult Result, string Message)
{
    public bool IsOk => Result == CustomItemValidationResult.Ok;
}

public class CharacterState
{
    private readonly CharacterRepository _repo;
    private readonly PlayerState _playerState;
    private bool _loaded;

    private NoCharacterValues? _noCharacterValues;
    private bool _applying;

    private ActiveCharacterSelection? _savedActive;
    private Task _activeSave = Task.CompletedTask;

    public CharacterState(CharacterRepository repo, PlayerState playerState)
    {
        _repo = repo;
        _playerState = playerState;
        _playerState.MainJobChanged += _ => OnJobChanged();
        _playerState.SubJobChanged += _ => OnJobChanged();
    }

    public List<Character> Characters { get; } = new();
    public Character? ActiveCharacter { get; private set; }
    public string? ActiveJobId { get; private set; }
    public event Action? OnChanged;

    public bool ActiveJobNotLeveled =>
        ActiveCharacter?.Jobs.FirstOrDefault(j => string.Equals(j.JobId, ActiveJobId, StringComparison.OrdinalIgnoreCase))
            is { Level: <= 0 };

    public bool IsLoaded { get; private set; }

    public string? SaveError { get; private set; }

    public async Task LoadAsync()
    {
        if (_loaded) return;
        _loaded = true;
        try
        {
            var loaded = await _repo.GetAllAsync();
            Characters.Clear();
            Characters.AddRange(loaded);
            foreach (var c in Characters) { c.IgnoredItems ??= new(); c.CustomItems ??= new(); }
            IsLoaded = true;
            await MigrateAsync();
            await RestoreActiveAsync();
        }
        catch
        {
            _loaded = false;
            throw;
        }
    }

    private async Task MigrateAsync()
    {
        var old = Characters.Where(c => c.SchemaVersion < CharacterProgress.CurrentSchemaVersion).ToList();
        if (old.Count == 0) return;
        var globalMerits = GlobalMerits();
        foreach (var character in old)
            CharacterProgress.MigrateToV2(character, globalMerits);
        await SaveAsync();
    }

    private async Task RestoreActiveAsync()
    {
        ActiveCharacterSelection? saved;
        try
        {
            saved = await _repo.GetActiveAsync();
        }
        catch (Exception)
        {
            return;
        }
        _savedActive = saved ?? new ActiveCharacterSelection(null, null);
        if (ActiveCharacter != null || saved?.CharacterId is not { } id) return;
        var character = Characters.FirstOrDefault(c => c.Id == id);
        if (character == null) return;
        var jobId = _playerState.HasEquippedGear() ? _playerState.MainJob : saved.JobId ?? _playerState.MainJob;
        SetActiveCharacter(character, jobId);
    }

    internal Task PendingActiveSave => _activeSave;

    private void SaveActive()
    {
        if (!IsLoaded) return;
        var selection = new ActiveCharacterSelection(ActiveCharacter?.Id, ActiveJobId);
        if (selection == _savedActive) return;
        _savedActive = selection;
        _activeSave = SaveActiveAfterAsync(_activeSave, selection);
    }

    private async Task SaveActiveAfterAsync(Task previous, ActiveCharacterSelection selection)
    {
        await previous;
        try
        {
            await _repo.SaveActiveAsync(selection);
        }
        catch (Exception ex)
        {
            SaveError = ex.Message;
            OnChanged?.Invoke();
        }
    }

    private Dictionary<string, int> GlobalMerits() => new()
    {
        ["HP"] = _playerState.MeritHP,
        ["MP"] = _playerState.MeritMP,
        ["STR"] = _playerState.MeritSTR,
        ["DEX"] = _playerState.MeritDEX,
        ["VIT"] = _playerState.MeritVIT,
        ["AGI"] = _playerState.MeritAGI,
        ["INT"] = _playerState.MeritINT,
        ["MND"] = _playerState.MeritMND,
        ["CHR"] = _playerState.MeritCHR,
        ["Crit Rate"] = _playerState.MeritCritRate,
    };

    public async Task SaveAsync()
    {
        try
        {
            await _repo.SaveAsync(Characters);
            if (SaveError != null)
            {
                SaveError = null;
                OnChanged?.Invoke();
            }
        }
        catch (UserDataStoreException ex)
        {
            SaveError = ex.Message;
            OnChanged?.Invoke();
        }
    }

    public Task SaveCharacterAsync(Character character)
    {
        if (ActiveCharacter is { } active && ReferenceEquals(active, character))
            SetActiveCharacter(character, ActiveJobId);
        return SaveAsync();
    }

    public GearAvailability CurrentAvailability =>
        ActiveCharacter is { } c ? GearAvailability.ForCharacter(c) : GearAvailability.NoCharacter;

    public void SetActiveCharacter(Character? character, string? jobId = null)
    {
        if (character != null && ActiveCharacter == null)
            _noCharacterValues = NoCharacterValues.From(_playerState);

        ActiveCharacter = character;

        if (character != null && (character.Jobs.Count > 0 || IsKnownJob(jobId)))
        {
            var job = FindJob(character, jobId) ?? character.Jobs[0];
            ActiveJobId = job.JobId;
            _applying = true;
            try
            {
                _playerState.LoadFromCharacter(character, job);
                ApplySubJobLevel(character);
            }
            finally
            {
                _applying = false;
            }
        }
        else
        {
            ActiveJobId = null;
            if (character == null) _playerState.ClearCharacterMerits();
            if (character == null && _noCharacterValues is { } saved)
            {
                _noCharacterValues = null;
                _applying = true;
                try { saved.Restore(_playerState); }
                finally { _applying = false; }
            }
        }

        SaveActive();
        OnChanged?.Invoke();
    }

    private static CharacterJob? FindJob(Character character, string? jobId)
    {
        if (!IsKnownJob(jobId)) return null;
        var job = character.Jobs.FirstOrDefault(j => string.Equals(j.JobId, jobId, StringComparison.OrdinalIgnoreCase));
        if (job != null) return job;
        CharacterProgress.EnsureAllJobs(character);
        return character.Jobs.First(j => string.Equals(j.JobId, jobId, StringComparison.OrdinalIgnoreCase));
    }

    private static bool IsKnownJob(string? jobId) =>
        jobId != null && CharacterProgress.AllJobs.Contains(jobId, StringComparer.OrdinalIgnoreCase);

    private void ApplySubJobLevel(Character character) =>
        _playerState.SubJobLevel = CharacterProgress.SubJobLevel(character, _playerState.SubJob,
            _playerState.MainJobLevel, _playerState.MasterLevel);

    private void OnJobChanged()
    {
        if (_applying || ActiveCharacter is not { } character) return;
        SetActiveCharacter(character, _playerState.MainJob);
    }

    private sealed record NoCharacterValues(int MainLevel, int SubLevel, int MasterLevel, int JobPoints,
        int HP, int MP, int STR, int DEX, int VIT, int AGI, int INT, int MND, int CHR, int CritRate)
    {
        public static NoCharacterValues From(PlayerState p) => new(p.MainJobLevel, p.SubJobLevel, p.MasterLevel, p.JobPoints,
            p.MeritHP, p.MeritMP, p.MeritSTR, p.MeritDEX, p.MeritVIT, p.MeritAGI, p.MeritINT, p.MeritMND, p.MeritCHR, p.MeritCritRate);

        public void Restore(PlayerState p)
        {
            p.MainJobLevel = MainLevel;
            p.MasterLevel = MasterLevel;
            p.SubJobLevel = SubLevel;
            p.JobPoints = JobPoints;
            p.MeritHP = HP; p.MeritMP = MP;
            p.MeritSTR = STR; p.MeritDEX = DEX; p.MeritVIT = VIT; p.MeritAGI = AGI;
            p.MeritINT = INT; p.MeritMND = MND; p.MeritCHR = CHR; p.MeritCritRate = CritRate;
        }
    }

    public int ApplyScanResults(Character character, IEnumerable<string> foundItemNames,
                                List<GearSetDefinition> setDefinitions, IReadOnlySet<string>? knownItemNames = null)
    {
        var knownVariants = new HashSet<string>(
            setDefinitions.SelectMany(s => s.Pieces).SelectMany(p => p.Variants),
            StringComparer.OrdinalIgnoreCase);
        if (knownItemNames != null) knownVariants.UnionWith(knownItemNames);

        var existingNames = new HashSet<string>(
            character.GearOwnership.Select(o => o.ItemName),
            StringComparer.OrdinalIgnoreCase);

        int added = 0;
        foreach (var name in foundItemNames)
        {
            if (!knownVariants.Contains(name) || existingNames.Contains(name)) continue;
            if (OneRankPiece(setDefinitions, name) is { } piece
                && piece.Variants.Any(v => StatusOf(character, v) == GearOwnershipStatus.Owned))
                continue;

            character.GearOwnership.Add(new GearPieceOwnership { ItemName = name, Status = GearOwnershipStatus.Owned });
            existingNames.Add(name);
            added++;
        }
        return added;
    }

    public static CustomItemValidation ValidateCustomItem(Character c, CustomItem item, IReadOnlySet<string> shippedNames)
    {
        var name = item.Name?.Trim() ?? "";
        if (name.Length == 0)
            return new(CustomItemValidationResult.NameEmpty, "Give the item a name.");
        if (shippedNames.Contains(name))
            return new(CustomItemValidationResult.NameIsShipped, $"\"{name}\" is already a shipped item name.");
        if (c.CustomItems.Any(o => o.Id != item.Id && string.Equals(o.Name?.Trim(), name, StringComparison.OrdinalIgnoreCase)))
            return new(CustomItemValidationResult.NameTaken, $"You already have a custom item named \"{name}\".");
        if (item.Augments.FirstOrDefault(a => a.Value != Math.Round(a.Value)) is { Key: { } fractional })
            return new(CustomItemValidationResult.ValueNotWhole, $"{fractional} must be a whole number.");
        return new(CustomItemValidationResult.Ok, "");
    }

    public static void SaveCustomItem(Character c, CustomItem item)
    {
        var index = c.CustomItems.FindIndex(o => o.Id == item.Id);
        if (index < 0)
        {
            c.CustomItems.Add(item);
            return;
        }

        var oldName = c.CustomItems[index].Name;
        c.CustomItems[index] = item;
        if (string.Equals(oldName, item.Name, StringComparison.Ordinal))
            return;

        foreach (var o in c.GearOwnership.Where(o => string.Equals(o.ItemName, oldName, StringComparison.OrdinalIgnoreCase)))
            o.ItemName = item.Name;
        for (var i = 0; i < c.IgnoredItems.Count; i++)
            if (string.Equals(c.IgnoredItems[i], oldName, StringComparison.OrdinalIgnoreCase))
                c.IgnoredItems[i] = item.Name;
    }

    public static void DeleteCustomItem(Character c, Guid id)
    {
        var item = c.CustomItems.FirstOrDefault(o => o.Id == id);
        if (item == null)
            return;

        c.CustomItems.Remove(item);
        c.GearOwnership.RemoveAll(o => string.Equals(o.ItemName, item.Name, StringComparison.OrdinalIgnoreCase));
        c.IgnoredItems.RemoveAll(n => string.Equals(n, item.Name, StringComparison.OrdinalIgnoreCase));
    }

    public void ApplyInvDumpImport(Character character, IEnumerable<string> toOwn, IEnumerable<string> toRemove,
                                   IEnumerable<CustomItem> newCustom, IReadOnlyList<GearSetDefinition> setDefinitions)
    {
        var added = new List<string>();
        foreach (var item in newCustom)
        {
            if (character.CustomItems.Any(c => string.Equals(c.Name, item.Name, StringComparison.OrdinalIgnoreCase)))
                item.Name = CustomItems.NextName(character, item.BaseItem);
            character.CustomItems.Add(item);
            added.Add(item.Name);
        }

        var owned = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in toOwn.Concat(added))
        {
            owned.Add(name);
            var existing = character.GearOwnership.FirstOrDefault(
                o => string.Equals(o.ItemName, name, StringComparison.OrdinalIgnoreCase));
            if (existing == null)
                character.GearOwnership.Add(new GearPieceOwnership { ItemName = name, Status = GearOwnershipStatus.Owned });
            else
                existing.Status = GearOwnershipStatus.Owned;

            if (OneRankPiece(setDefinitions, name) is { } piece)
                character.GearOwnership.RemoveAll(o => o.Status == GearOwnershipStatus.Owned
                    && !string.Equals(o.ItemName, name, StringComparison.OrdinalIgnoreCase)
                    && piece.Variants.Contains(o.ItemName, StringComparer.OrdinalIgnoreCase));
        }

        var remove = new HashSet<string>(toRemove, StringComparer.OrdinalIgnoreCase);
        remove.ExceptWith(owned);
        character.GearOwnership.RemoveAll(o => o.Status == GearOwnershipStatus.Owned && remove.Contains(o.ItemName));
    }

    public void CycleOwnership(Character character, string itemName, IReadOnlyList<GearSetDefinition> setDefinitions)
    {
        var existing = character.GearOwnership.FirstOrDefault(
            o => string.Equals(o.ItemName, itemName, StringComparison.OrdinalIgnoreCase));

        if (existing == null)
        {
            character.GearOwnership.Add(new GearPieceOwnership { ItemName = itemName, Status = GearOwnershipStatus.Wanted });
            return;
        }

        switch (existing.Status)
        {
            case GearOwnershipStatus.Wanted:
                existing.Status = GearOwnershipStatus.WorkingOn;
                break;
            case GearOwnershipStatus.WorkingOn:
                existing.Status = GearOwnershipStatus.Owned;
                if (OneRankPiece(setDefinitions, itemName) is { } piece)
                    character.GearOwnership.RemoveAll(o => o.Status == GearOwnershipStatus.Owned
                        && !string.Equals(o.ItemName, itemName, StringComparison.OrdinalIgnoreCase)
                        && piece.Variants.Contains(o.ItemName, StringComparer.OrdinalIgnoreCase));
                break;
            default:
                character.GearOwnership.Remove(existing);
                break;
        }
    }

    private static GearPieceDefinition? OneRankPiece(IEnumerable<GearSetDefinition> setDefinitions, string itemName) =>
        setDefinitions.Where(s => s.OneRankOwned)
            .SelectMany(s => s.Pieces)
            .FirstOrDefault(p => p.Variants.Contains(itemName, StringComparer.OrdinalIgnoreCase));

    private static GearOwnershipStatus? StatusOf(Character character, string itemName) =>
        character.GearOwnership.FirstOrDefault(
            o => string.Equals(o.ItemName, itemName, StringComparison.OrdinalIgnoreCase))?.Status;
}
