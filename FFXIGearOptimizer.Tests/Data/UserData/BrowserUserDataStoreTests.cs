using AwesomeAssertions;
using FFXIGearOptimizer.Core.Data.UserData;
using FFXIGearOptimizer.UI.Shared.Services;
using Microsoft.JSInterop;

namespace FFXIGearOptimizer.Tests.Data.UserData;

public class BrowserUserDataStoreTests
{
    /// <summary>Records every interop call; behaves like localStorage behind the JS module.</summary>
    private sealed class FakeJs : IJSRuntime, IJSObjectReference
    {
        public readonly List<(string Identifier, object?[] Args)> Calls = new();
        public readonly Dictionary<string, string> Storage = new();
        public Exception? ThrowOnSet;
        public Exception? ThrowOnGet;
        public Exception? ThrowOnRemove;
        public Exception? ThrowOnKeys;
        public Exception? ThrowOnImport;

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args) =>
            InvokeAsync<TValue>(identifier, CancellationToken.None, args);

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
        {
            args ??= [];
            Calls.Add((identifier, args));
            object? result = null;
            switch (identifier)
            {
                case "import":
                    if (ThrowOnImport != null) throw ThrowOnImport;
                    result = this;
                    break;
                case "get":
                    if (ThrowOnGet != null) throw ThrowOnGet;
                    result = Storage.TryGetValue((string)args[0]!, out var v) ? v : null;
                    break;
                case "set":
                    if (ThrowOnSet != null) throw ThrowOnSet;
                    Storage[(string)args[0]!] = (string)args[1]!;
                    break;
                case "remove":
                    if (ThrowOnRemove != null) throw ThrowOnRemove;
                    Storage.Remove((string)args[0]!);
                    break;
                case "keys":
                    if (ThrowOnKeys != null) throw ThrowOnKeys;
                    result = Storage.Keys.Where(k => k.StartsWith((string)args[0]!, StringComparison.Ordinal)).ToArray();
                    break;
            }
            return ValueTask.FromResult((TValue)result!);
        }

        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }

    [Fact]
    public async Task BrowserStore_UsesPrefixedKeys()
    {
        var js = new FakeJs();
        var store = new BrowserUserDataStore(js);

        await store.SetAsync("characters", "[]");
        var value = await store.GetAsync("characters");

        value.Should().Be("[]");
        js.Storage.Keys.Should().BeEquivalentTo(["ffxigo:characters"]);
        js.Calls.Should().Contain(c => c.Identifier == "import"
            && (string)c.Args[0]! == "./_content/FFXIGearOptimizer.UI.Shared/js/userDataStore.js");
        js.Calls.Should().Contain(c => c.Identifier == "set" && (string)c.Args[0]! == "ffxigo:characters");
        js.Calls.Should().Contain(c => c.Identifier == "get" && (string)c.Args[0]! == "ffxigo:characters");
        js.Calls.Count(c => c.Identifier == "import").Should().Be(1, "the module is imported once and reused");
    }

    [Fact]
    public async Task BrowserStore_ListKeys_StripsPrefix_AndDeleteRemoves()
    {
        var js = new FakeJs();
        var store = new BrowserUserDataStore(js);
        await store.SetAsync("profiles/a", "1");
        await store.SetAsync("profiles/b", "2");
        await store.SetAsync("characters", "[]");

        (await store.ListKeysAsync("profiles/")).Should().BeEquivalentTo(["profiles/a", "profiles/b"]);
        js.Calls.Should().Contain(c => c.Identifier == "keys" && (string)c.Args[0]! == "ffxigo:profiles/");

        await store.DeleteAsync("profiles/a");
        js.Calls.Should().Contain(c => c.Identifier == "remove" && (string)c.Args[0]! == "ffxigo:profiles/a");
        (await store.GetAsync("profiles/a")).Should().BeNull();
    }

    [Fact]
    public async Task BrowserStore_QuotaExceeded_ThrowsUserDataStoreException()
    {
        var js = new FakeJs { ThrowOnSet = new JSException("QuotaExceededError: The quota has been exceeded.") };
        var store = new BrowserUserDataStore(js);

        var act = () => store.SetAsync("characters", new string('x', 100));

        (await act.Should().ThrowAsync<UserDataStoreException>())
            .Which.Message.Should().Contain("storage is full");
    }

    [Fact]
    public async Task BrowserStore_JsFailureOnGet_ThrowsUserDataStoreException()
    {
        var store = new BrowserUserDataStore(new FakeJs { ThrowOnGet = new JSException("SecurityError: access denied") });
        var act = () => store.GetAsync("characters");
        await act.Should().ThrowAsync<UserDataStoreException>();
    }

    [Fact]
    public async Task BrowserStore_JsFailureOnDelete_ThrowsUserDataStoreException()
    {
        var store = new BrowserUserDataStore(new FakeJs { ThrowOnRemove = new JSException("SecurityError: access denied") });
        var act = () => store.DeleteAsync("characters");
        await act.Should().ThrowAsync<UserDataStoreException>();
    }

    [Fact]
    public async Task BrowserStore_JsFailureOnListKeys_ThrowsUserDataStoreException()
    {
        var store = new BrowserUserDataStore(new FakeJs { ThrowOnKeys = new JSException("SecurityError: access denied") });
        var act = () => store.ListKeysAsync("profiles/");
        await act.Should().ThrowAsync<UserDataStoreException>();
    }

    [Fact]
    public async Task BrowserStore_BeforeInteractive_ThrowsClearInvalidOperation()
    {
        // During prerender Blazor's IJSRuntime throws InvalidOperationException for any interop call.
        var js = new FakeJs { ThrowOnImport = new InvalidOperationException("JavaScript interop calls cannot be issued at this time.") };
        var store = new BrowserUserDataStore(js);

        var act = () => store.GetAsync("characters");

        (await act.Should().ThrowAsync<InvalidOperationException>())
            .Which.Message.Should().Contain("OnAfterRenderAsync");

        // Once interactive, the same store works (a failed import is not cached).
        js.ThrowOnImport = null;
        (await store.GetAsync("characters")).Should().BeNull();
    }
}
