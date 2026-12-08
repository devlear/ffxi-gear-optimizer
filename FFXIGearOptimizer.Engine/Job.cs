namespace FFXIGearOptimizer.Engine;

/// <summary>The 22 jobs.</summary>
public enum Job { War, Mnk, Whm, Blm, Rdm, Thf, Pld, Drk, Bst, Brd, Rng, Smn, Sam, Nin, Drg, Blu, Cor, Pup, Dnc, Sch, Geo, Run }

/// <summary>Job helpers.</summary>
public static class JobInfo
{
    public const int Count = 22;

    /// <summary>Upper-case abbreviation as used in the rebuilt data ("WAR").</summary>
    public static string Abbreviation(this Job job) => job.ToString().ToUpperInvariant();

    /// <summary>Parses "WAR", "war" or "War".</summary>
    public static bool TryParse(string text, out Job job) => Enum.TryParse(text, ignoreCase: true, out job) && Enum.IsDefined(job);

    /// <summary>Spec 01 §4.2 / §8 A8: jobs that have MP.</summary>
    public static bool HasMp(this Job job) => job is Job.Whm or Job.Blm or Job.Rdm or Job.Pld or Job.Drk or Job.Brd
        or Job.Smn or Job.Blu or Job.Sch or Job.Geo or Job.Run;
}
