using System.Text;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace OneSchema.AspNetCore.Authentication;

/// <summary>
/// OneSchema JWT context for generating and validating embed tokens.
/// </summary>
/// <remarks>
/// Constructing the context never fails, so it can be resolved on a host whose OneSchema settings
/// are not set. Generating or validating a token on such a host throws
/// <see cref="InvalidOperationException"/>; check <see cref="IsConfigured"/> first, or guard the
/// endpoint with <see cref="OneSchemaConfigurationExtensions.RequireOneSchemaConfigured{TBuilder}"/>.
/// </remarks>
public class OneSchemaJwtContext
{
    private readonly JsonWebTokenHandler _tokenHandler = new();
    private readonly OneSchemaJwtOptions _options;
    private readonly Lazy<(TokenValidationParameters Validation, SigningCredentials Signing)> _keys;

    /// <summary>Creates the context. The signing key is built on first use, so this never throws.</summary>
    public OneSchemaJwtContext(IOptions<OneSchemaJwtOptions> options)
    {
        _options = options.Value;
        IsConfigured = _options.IsConfigured;
        _keys = new Lazy<(TokenValidationParameters, SigningCredentials)>(CreateKeys);
    }

    /// <summary>
    /// Whether the client id and client secret are both set, so tokens can be generated and validated.
    /// </summary>
    public bool IsConfigured { get; }

    /// <summary>
    /// Generates a signed JWT used to embed a user in a OneSchema API request.
    /// </summary>
    /// <param name="userId">The user identifier to embed in the <c>user_id</c> claim.</param>
    /// <param name="additionalClaims">Additional claims to sign into the token. The dictionary is not modified.</param>
    /// <remarks>
    /// The token expires after <see cref="OneSchemaJwtOptions.EmbedTokenLifetime"/> and carries a
    /// unique <c>jti</c> unless <paramref name="additionalClaims"/> supplies one.
    /// </remarks>
    /// <returns>A compact-serialized JWT string.</returns>
    /// <exception cref="InvalidOperationException">The client id or client secret is not set.</exception>
    public string GenerateEmbedToken(string userId, IDictionary<string, object>? additionalClaims = null)
    {
        var claims = additionalClaims is null
            ? new Dictionary<string, object>()
            : new Dictionary<string, object>(additionalClaims);

        claims.Add(OneSchemaClaimTypes.UserId, userId);

        // A unique id per token, which OneSchema counts session limits by when they are enabled.
        claims.TryAdd(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString());

        var descriptor = new SecurityTokenDescriptor
        {
            Issuer = _options.ClientId,
            Claims = claims,
            SigningCredentials = _keys.Value.Signing,
            IssuedAt = DateTime.UtcNow,
            Expires = DateTime.UtcNow.Add(_options.EmbedTokenLifetime)
        };

        return _tokenHandler.CreateToken(descriptor);
    }

    /// <summary>
    /// Validates a signed JWT and returns the result.
    /// </summary>
    /// <param name="token">The compact-serialized JWT.</param>
    /// <exception cref="InvalidOperationException">The client id or client secret is not set.</exception>
    public async Task<TokenValidationResult> ValidateTokenAsync(string token)
    {
        return await _tokenHandler.ValidateTokenAsync(token, _keys.Value.Validation);
    }

    private (TokenValidationParameters, SigningCredentials) CreateKeys()
    {
        if (!_options.IsConfigured)
            throw new InvalidOperationException(
                "OneSchema JWT validation is not configured: set OneSchemaJwtOptions.ClientId and ClientSecret.");

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(_options.ClientSecret));

        var validation = new TokenValidationParameters
        {
            ValidateIssuer = true,
            ValidIssuer = _options.ClientId,
            ValidateAudience = false,
            ValidateLifetime = true,
            ClockSkew = _options.ClockSkew,
            IssuerSigningKey = key,
            ValidateIssuerSigningKey = true
        };

        return (validation, new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
    }
}
