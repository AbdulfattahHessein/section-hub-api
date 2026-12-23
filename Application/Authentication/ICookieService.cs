namespace Application.Authentication;

public interface ICookieService
{
    void SaveToken(string token, DateTimeOffset expires);
    void DeleteToken();

    /// <summary>Persists the rotating refresh credential (scoped to the auth endpoints).</summary>
    void SaveRefresh(string token, DateTimeOffset expires);
    void DeleteRefresh();

    /// <summary>The raw refresh token of this request, if the browser sent one.</summary>
    string? ReadRefresh();
}
