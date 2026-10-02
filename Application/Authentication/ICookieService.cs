namespace Application.Authentication;

public interface ICookieService
{
    void SaveToken(string token, DateTimeOffset expires);
    void DeleteToken();
}
