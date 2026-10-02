using Application.Authentication;
using Domain.Modules.Identity;
using Microsoft.AspNetCore.Identity;

namespace Infrastructure.Authentication;

public sealed class PasswordService(IPasswordHasher<User> hasher) : IPasswordService
{
    public string HashPassword(User user, string password) => hasher.HashPassword(user, password);

    public bool VerifyPassword(User user, string passwordHash, string providedPassword) =>
        hasher.VerifyHashedPassword(user, passwordHash, providedPassword)
        != PasswordVerificationResult.Failed;
}
