// FFXIGearOptimizer.Core/Player/CharacterState.cs
using FFXIGearOptimizer.Core.Data;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.Core.GearSets;
using FFXIGearOptimizer.Core.Missions;

namespace FFXIGearOptimizer.Core.PlayerConfig;

public class CharacterState
{
    private readonly CharacterRepository _repo;
    private readonly PlayerState _playerState;
    private bool _loaded;

    // The no-character values (levels and global merits) from before a character was made active; restored when
    // "No character" is selected again, so the character's values don't become the global ones.
    private NoCharacterValues? _noCharacterValues;
    private bool _applying;

    // The active character and job last saved (or read back by LoadAsync); a change is saved once. Saves run one after
    // another, each after the previous (which never throws).
    private ActiveCharacterSelection? _savedActive;
    private Task _activeSave = Task.CompletedTask;

    public CharacterState(CharacterRepository repo, PlayerState playerState)
    {
        _repo = repo;
        _playerState = playerState;
        // With a character, the main job's level, JP and ML and the sub job's level come from the character (R14).
        _playerState.MainJobChanged += _ => OnJobChanged();
        _playerState.SubJobChanged += _ => OnJobChanged();
    }

    public List<Character> Characters { get; } = new();
    public Character? ActiveCharacter { get; private set; }
    public string? ActiveJobId { get; private set; }
    public event Action? OnChanged;

    /// <summary>True when the active character hasn't leveled its active job (level 0), so the Command Center can say so.</summary>
    public bool ActiveJobNotLeveled =>
        ActiveCharacter?.Jobs.FirstOrDefault(j => string.Equals(j.JobId, ActiveJobId, StringComparison.OrdinalIgnoreCase))
            is { Level: <= 0 };

    /// <summary>True once <see cref="LoadAsync"/> has read the saved characters.</summary>
    public bool IsLoaded { get; private set; }

    /// <summary>The message of the last failed save (for example, browser storage full); null after a successful save.</summary>
    public string? SaveError { get; private set; }

    /// <summary>
    /// Reads the saved characters once and makes the last active character (and its main job) active again, through
    /// <see cref="SetActiveCharacter"/>; with no saved one, or one since deleted, it stays "no character". On the website
    /// this must run after first render (browser storage is unreachable during prerender).
    /// </summary>
    public async Task LoadAsync()
    {
        if (_loaded) return;
        _loaded = true;
        try
        {
            var loaded = await _repo.GetAllAsync();
            Characters.Clear();
            Characters.AddRange(loaded);
            IsLoaded = true;
            await MigrateAsync();
            await RestoreActiveAsync();
        }
        catch
        {
            _loaded = false; // allow a retry
            throw;
        }
    }

    /// <summary>
    /// Migrates characters saved before the current schema (<see cref="CharacterProgress.MigrateToV2"/>), taking
    /// general merits from the global <see cref="PlayerState"/> values so results don't change, and saves once if
    /// any character changed.
    /// </summary>
    private async Task MigrateAsync()
    {
        var old = Characters.Where(c => c.SchemaVersion < CharacterProgress.CurrentSchemaVersion).ToList();
        if (old.Count == 0) return;
        var globalMerits = GlobalMerits();
        foreach (var character in old)
            CharacterProgress.MigrateToV2(character, globalMerits);
        await SaveAsync();
    }

    // The last session's active character, when it still exists. Its saved main job is used unless gear is already
    // equipped (changing the job then would leave that gear on the wrong job); then the current main job is kept.
    private async Task RestoreActiveAsync()
    {
        ActiveCharacterSelection? saved;
        try
        {
            saved = await _repo.GetActiveAsync();
        }
        catch (Exception)
        {
            return; // unreadable: start with no character rather than fail the load
        }
        _savedActive = saved ?? new ActiveCharacterSelection(null, null);
        if (ActiveCharacter != null || saved?.CharacterId is not { } id) return;
        var character = Characters.FirstOrDefault(c => c.Id == id);
        if (character == null) return; // deleted since: no character
        var jobId = _playerState.HasEquippedGear() ? _playerState.MainJob : saved.JobId ?? _playerState.MainJob;
        SetActiveCharacter(character, jobId);
    }

    /// <summary>Test seam: the save of the active character started by the last change (complete when none is pending).</summary>
    internal Task PendingActiveSave => _activeSave;

    // Saves the active character and job when they changed since the last save. Only after LoadAsync has read the saved
    // one, so a change before then can't overwrite it. A failure goes to SaveError, like SaveAsync's.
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

    /// <summary>
    /// Saves the characters. A store failure does not throw: the in-memory state is kept,
    /// <see cref="SaveError"/> carries the message and <see cref="OnChanged"/> fires so the UI can show it.
    /// </summary>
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

    /// <summary>
    /// The gear the optimizers may use: the active character's (<see cref="GearAvailability.ForCharacter"/>), else
    /// <see cref="GearAvailability.NoCharacter"/> (everything max, rewards suggested).
    /// </summary>
    public GearAvailability CurrentAvailability =>
        ActiveCharacter is { } c ? GearAvailability.ForCharacter(c) : GearAvailability.NoCharacter;

    /// <summary>
    /// Makes <paramref name="character"/> active and loads its job <paramref name="jobId"/> (level, JP, ML, merits and the
    /// sub job's level) into <see cref="PlayerState"/>. With no <paramref name="jobId"/> the character's first job is used;
    /// a valid job the character has no row for gets one at level 0. Null returns to no-character mode and restores the
    /// level and merit values from before the first character was made active. The choice is saved, so the next
    /// session's <see cref="LoadAsync"/> restores it.
    /// </summary>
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

    // The job row for jobId; for a valid job the character lacks (characters saved before every job had a row), the rows
    // are added at level 0 first. Null when jobId is null or not a job.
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

    // Main or sub job changed in the Command Center while a character is active: reload that job's values.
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
            p.MasterLevel = MasterLevel; // before the sub level, whose cap depends on it
            p.SubJobLevel = SubLevel;
            p.JobPoints = JobPoints;
            p.MeritHP = HP; p.MeritMP = MP;
            p.MeritSTR = STR; p.MeritDEX = DEX; p.MeritVIT = VIT; p.MeritAGI = AGI;
            p.MeritINT = INT; p.MeritMND = MND; p.MeritCHR = CHR; p.MeritCritRate = CritRate;
        }
    }

    public int ApplyScanResults(Character character, IEnumerable<string> foundItemNames,
                                List<GearSetDefinition> setDefinitions)
    {
        var knownVariants = new HashSet<string>(
            setDefinitions.SelectMany(s => s.Pieces).SelectMany(p => p.Variants),
            StringComparer.OrdinalIgnoreCase);

        var existingNames = new HashSet<string>(
            character.GearOwnership.Select(o => o.ItemName),
            StringComparer.OrdinalIgnoreCase);

        int added = 0;
        foreach (var name in foundItemNames)
        {
            if (knownVariants.Contains(name) && !existingNames.Contains(name))
            {
                character.GearOwnership.Add(new GearPieceOwnership { ItemName = name, Status = GearOwnershipStatus.Owned });
                existingNames.Add(name);
                added++;
            }
        }
        return added;
    }
}
