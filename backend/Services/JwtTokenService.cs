using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using ExamSphere.Api.Models;
using Microsoft.IdentityModel.Tokens;

namespace ExamSphere.Api.Services;

public sealed class JwtSettings
{
    public string Secret { get; init; } = string.Empty;
    public string Issuer { get; init; } = "ExamSphere.Api";
    public string Audience { get; init; } = "ExamSphere.Client";
    public int ExpiryMinutes { get; init; } = 180;
}

public interface IJwtTokenService
{
    (string Token, DateTimeOffset ExpiresAtUtc) GenerateToken(User user);
}

/// <summary>
/// Generates signed JWT Bearer tokens carrying user identity and role claims.
/// </summary>
public class JwtTokenService(JwtSettings settings) : IJwtTokenService
{
    public (string Token, DateTimeOffset ExpiresAtUtc) GenerateToken(User user)
    {
        var expiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(settings.ExpiryMinutes);
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(settings.Secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new(ClaimTypes.Email, user.Email),
            new(ClaimTypes.Name, user.FullName),
            new(ClaimTypes.Role, user.Role.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        };

        var tokenDescriptor = new JwtSecurityToken(
            issuer: settings.Issuer,
            audience: settings.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: expiresAtUtc.UtcDateTime,
            signingCredentials: credentials);

        var encodedToken = new JwtSecurityTokenHandler().WriteToken(tokenDescriptor);
        return (encodedToken, expiresAtUtc);
    }
}
