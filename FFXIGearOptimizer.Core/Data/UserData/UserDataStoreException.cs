namespace FFXIGearOptimizer.Core.Data.UserData;

/// <summary>A saved-data write failed (disk IO, permissions, browser storage quota). The message is user-facing.</summary>
public sealed class UserDataStoreException : Exception
{
    public UserDataStoreException(string message) : base(message) { }
    public UserDataStoreException(string message, Exception innerException) : base(message, innerException) { }
}
