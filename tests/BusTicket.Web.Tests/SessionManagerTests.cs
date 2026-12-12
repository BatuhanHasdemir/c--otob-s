using BusTicket.Contracts.Auth;
using BusTicket.Web.Auth;

namespace BusTicket.Web.Tests;

public sealed class SessionManagerTests
{
    private readonly FakeAuthApi _api = new();
    private readonly FakeSessionStorage _storage = new();
    private readonly ManualTimeProvider _time = new();

    private SessionManager CreateSession() => Sessions.Create(_api, _storage, _time);

    [Fact]
    public async Task Restore_without_a_stored_token_stays_signed_out_and_calls_nothing()
    {
        var session = CreateSession();

        await session.EnsureRestoredAsync();

        Assert.Null(session.Current);
        Assert.Empty(_api.RefreshCalls);
    }

    [Fact]
    public async Task Restore_exchanges_the_stored_token_once_and_rotates_it()
    {
        _storage.RefreshToken = "rt-stored";
        var session = CreateSession();

        await Task.WhenAll(session.EnsureRestoredAsync(), session.EnsureRestoredAsync(), session.EnsureRestoredAsync());

        Assert.Equal(["rt-stored"], _api.RefreshCalls);
        Assert.NotNull(session.Current);
        Assert.Equal("rt-1", _storage.RefreshToken);
        Assert.Equal(0, _storage.WritesOutsideLock);
    }

    [Fact]
    public async Task Restore_with_a_rejected_token_clears_it()
    {
        _storage.RefreshToken = "rt-revoked";
        _api.OnRefresh = _ => Task.FromResult<AuthResponse?>(null);
        var session = CreateSession();

        await session.EnsureRestoredAsync();

        Assert.Null(session.Current);
        Assert.Null(_storage.RefreshToken);
    }

    [Fact]
    public async Task Restore_when_the_api_is_unreachable_keeps_the_token_for_the_next_page_load()
    {
        _storage.RefreshToken = "rt-stored";
        _api.OnRefresh = _ => Task.FromException<AuthResponse?>(new HttpRequestException("offline"));
        var session = CreateSession();

        await session.EnsureRestoredAsync();

        Assert.Null(session.Current);
        Assert.Equal("rt-stored", _storage.RefreshToken);
    }

    [Fact]
    public async Task Login_stores_the_refresh_token_under_the_lock_and_raises_changed()
    {
        var session = CreateSession();
        var changes = 0;
        session.Changed += () => changes++;

        var user = await session.LoginAsync(new LoginRequest("zeynep@example.com", "parola-parola"), TestContext.Current.CancellationToken);

        Assert.Equal("Zeynep Arslan", user.FullName);
        Assert.Equal("rt-1", _storage.RefreshToken);
        Assert.NotNull(session.Current);
        Assert.Equal(1, changes);
        Assert.Equal(0, _storage.WritesOutsideLock);
    }

    [Fact]
    public async Task Concurrent_refreshes_of_the_same_stale_token_share_one_server_call()
    {
        var session = CreateSession();
        await session.LoginAsync(new LoginRequest("zeynep@example.com", "parola-parola"), TestContext.Current.CancellationToken);
        var stale = session.Current!.AccessToken;
        var release = new TaskCompletionSource();
        _api.OnRefresh = async _ =>
        {
            await release.Task;
            return _api.Issue();
        };

        var callers = Enumerable.Range(0, 5).Select(_ => session.RefreshAsync(stale, TestContext.Current.CancellationToken)).ToList();
        release.SetResult();
        var tokens = await Task.WhenAll(callers);

        Assert.Single(_api.RefreshCalls);
        Assert.All(tokens, token => Assert.Equal(session.Current!.AccessToken, token));
        Assert.NotEqual(stale, tokens[0]);
    }

    [Fact]
    public async Task Refresh_of_an_already_replaced_token_returns_the_current_one_without_a_call()
    {
        var session = CreateSession();
        await session.LoginAsync(new LoginRequest("zeynep@example.com", "parola-parola"), TestContext.Current.CancellationToken);

        var token = await session.RefreshAsync("an-older-access-token", TestContext.Current.CancellationToken);

        Assert.Equal(session.Current!.AccessToken, token);
        Assert.Empty(_api.RefreshCalls);
    }

    [Fact]
    public async Task Refresh_uses_the_token_another_tab_rotated_into_storage()
    {
        var session = CreateSession();
        await session.LoginAsync(new LoginRequest("zeynep@example.com", "parola-parola"), TestContext.Current.CancellationToken);
        _storage.RefreshToken = "rt-rotated-by-another-tab";

        await session.RefreshAsync(session.Current!.AccessToken, TestContext.Current.CancellationToken);

        Assert.Equal(["rt-rotated-by-another-tab"], _api.RefreshCalls);
    }

    [Fact]
    public async Task Rejected_refresh_ends_the_session()
    {
        var session = CreateSession();
        await session.LoginAsync(new LoginRequest("zeynep@example.com", "parola-parola"), TestContext.Current.CancellationToken);
        _api.OnRefresh = _ => Task.FromResult<AuthResponse?>(null);

        var token = await session.RefreshAsync(session.Current!.AccessToken, TestContext.Current.CancellationToken);

        Assert.Null(token);
        Assert.Null(session.Current);
        Assert.Null(_storage.RefreshToken);
        Assert.Equal(0, _storage.WritesOutsideLock);
    }

    [Fact]
    public async Task Access_token_is_refreshed_ahead_of_expiry()
    {
        var session = CreateSession();
        await session.LoginAsync(new LoginRequest("zeynep@example.com", "parola-parola"), TestContext.Current.CancellationToken);
        var first = session.Current!.AccessToken;

        _time.Now = _api.ExpiresAtUtc - TimeSpan.FromMinutes(5);
        Assert.Equal(first, await session.GetAccessTokenAsync(TestContext.Current.CancellationToken));
        Assert.Empty(_api.RefreshCalls);

        _api.ExpiresAtUtc = _api.ExpiresAtUtc.AddMinutes(15);
        _time.Now = session.Current.AccessTokenExpiresAtUtc - TimeSpan.FromSeconds(10);
        var second = await session.GetAccessTokenAsync(TestContext.Current.CancellationToken);

        Assert.NotEqual(first, second);
        Assert.Single(_api.RefreshCalls);
    }

    [Fact]
    public async Task Logout_clears_locally_and_revokes_on_the_server()
    {
        var session = CreateSession();
        await session.LoginAsync(new LoginRequest("zeynep@example.com", "parola-parola"), TestContext.Current.CancellationToken);

        await session.LogoutAsync();

        Assert.Null(session.Current);
        Assert.Null(_storage.RefreshToken);
        Assert.Equal(["rt-1"], _api.LogoutCalls);
        Assert.Null(await session.GetAccessTokenAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Logout_still_signs_out_when_the_server_is_unreachable()
    {
        var session = CreateSession();
        await session.LoginAsync(new LoginRequest("zeynep@example.com", "parola-parola"), TestContext.Current.CancellationToken);
        _api.LogoutFailure = new HttpRequestException("offline");

        await session.LogoutAsync();
        await session.LogoutAsync();
        Assert.Equal("rt-1", Assert.Single(_api.LogoutCalls));

        Assert.Null(session.Current);
        Assert.Null(_storage.RefreshToken);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Logout_and_login_serialize_without_mixing_owners(bool loginFirst)
    {
        var ct = TestContext.Current.CancellationToken;
        var cleared = new List<Guid>();
        var storage = new FakeSessionStorage { OnClearConnectingAttempts = cleared.Add };
        var session = Sessions.Create(_api, storage, _time);
        var first = _api.Issue();
        var a = first.User with { Id = Guid.NewGuid(), Email = "a@example.com" };
        await session.AcceptAsync(first with { User = a });
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        storage.BeforeWrite = token =>
        {
            if ((token is not null) != loginFirst) return Task.CompletedTask;
            entered.SetResult();
            return release.Task;
        };

        Task<UserInfo> Login() => session.LoginAsync(new LoginRequest("zeynep@example.com", "parola-parola"), ct);
        Task leading = loginFirst ? Login() : session.LogoutAsync();
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Equal(a, session.Current?.User);
        Task queued = loginFirst ? session.LogoutAsync() : Login();
        Assert.False(queued.IsCompleted);
        release.SetResult();
        await Task.WhenAll(leading, queued).WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.Equal("zeynep@example.com", session.Current?.User.Email);
        Assert.Equal("rt-2", storage.RefreshToken);
        Assert.Equal(0, storage.WritesOutsideLock);
        Assert.Equal(a.Id, Assert.Single(cleared));
        Assert.Equal(first.RefreshToken, Assert.Single(_api.LogoutCalls));
    }

    [Fact]
    public async Task Logout_during_rotation_clears_successor_and_submits_original_once()
    {
        var ct = TestContext.Current.CancellationToken;
        var session = CreateSession();
        var first = _api.Issue();
        await session.AcceptAsync(first);
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _storage.BeforeWrite = token =>
        {
            if (token is null) return Task.CompletedTask;
            entered.SetResult();
            return release.Task;
        };
        var rotation = session.RefreshAsync(first.AccessToken, ct);
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5), ct);
        var logout = session.LogoutAsync();
        var duplicate = session.LogoutAsync();
        release.SetResult();
        await Task.WhenAll(rotation, logout, duplicate).WaitAsync(TimeSpan.FromSeconds(5), ct);
        Assert.Null(session.Current);
        Assert.Null(_storage.RefreshToken);
        Assert.Equal(first.RefreshToken, Assert.Single(_api.LogoutCalls));
    }

    [Fact]
    public async Task Logout_leaves_another_tabs_replacement_token_untouched()
    {
        var session = CreateSession();
        await session.AcceptAsync(_api.Issue());
        _storage.RefreshToken = "another-login";
        await session.LogoutAsync();
        Assert.Equal("another-login", _storage.RefreshToken);
        Assert.Equal("rt-1", Assert.Single(_api.LogoutCalls));
        Assert.Null(session.Current);
    }
}
