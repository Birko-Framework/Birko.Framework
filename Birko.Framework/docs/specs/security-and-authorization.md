---
area: security-and-authorization
generated-at: 10f5f01e9cc2402b00cc4b7c3d0666e473223824
generated-on: 2026-12-29
sources:
  - ../Birko.Communication.AspNetCore/OwnedCrud/OwnedCrudResults.cs
  - ../Birko.Communication.AspNetCore/OwnedCrud/OwnerAccess.cs
  - ../Birko.Communication.REST.Server/Middleware/RestAuthenticationConfiguration.cs
  - ../Birko.Communication.REST.Server/Middleware/RestAuthenticationMiddleware.cs
  - ../Birko.Communication.REST.Server/Middleware/RestAuthenticationService.cs
  - ../Birko.Communication.SOAP/Middleware/SoapAuthenticationConfiguration.cs
  - ../Birko.Communication.SOAP/Middleware/SoapAuthenticationService.cs
  - ../Birko.Communication.SSE/Middleware/SseAuthenticationConfiguration.cs
  - ../Birko.Communication.SSE/Middleware/SseAuthenticationMiddleware.cs
  - ../Birko.Communication.SSE/Middleware/SseAuthenticationService.cs
  - ../Birko.Communication.WebSocket/Middleware/WebSocketAuthenticationGate.cs
  - ../Birko.Communication.WebSocket/Services/WebSocketAuthenticationConfiguration.cs
  - ../Birko.Communication.WebSocket/Services/WebSocketAuthenticationService.cs
  - ../Birko.Health.Security.Grants/StaleGrantHealthCheck.cs
  - ../Birko.Security.AspNetCore/Authentication/BirkoForwardedHeadersOptions.cs
  - ../Birko.Security.AspNetCore/Authentication/JwtAuthenticationOptions.cs
  - ../Birko.Security.AspNetCore/Authentication/JwtBearerExtensions.cs
  - ../Birko.Security.AspNetCore/Authentication/JwtClaimNames.cs
  - ../Birko.Security.AspNetCore/Authentication/LoopbackBypass.cs
  - ../Birko.Security.AspNetCore/Authentication/TokenServiceAdapter.cs
  - ../Birko.Security.AspNetCore/Authorization/ClaimsPermissionChecker.cs
  - ../Birko.Security.AspNetCore/Authorization/IAppliesWildcardOption.cs
  - ../Birko.Security.AspNetCore/Authorization/IUserPermissionResolver.cs
  - ../Birko.Security.AspNetCore/Authorization/PermissionEndpointFilter.cs
  - ../Birko.Security.AspNetCore/Authorization/PermissionResolutionMiddleware.cs
  - ../Birko.Security.AspNetCore/Authorization/WildcardPermission.cs
  - ../Birko.Security.AspNetCore/Extensions/ForwardedHeadersExtensions.cs
  - ../Birko.Security.AspNetCore/Extensions/LoopbackBypassExtensions.cs
  - ../Birko.Security.AspNetCore/Extensions/PermissionResolutionExtensions.cs
  - ../Birko.Security.AspNetCore/Extensions/SecurityServiceExtensions.cs
  - ../Birko.Security.AspNetCore/User/ClaimMappingOptions.cs
  - ../Birko.Security.AspNetCore/User/ClaimsCurrentUser.cs
  - ../Birko.Security.AspNetCore/User/CurrentUserOwnerAccessExtensions.cs
  - ../Birko.Security.AspNetCore/User/CurrentUserSubject.cs
  - ../Birko.Security.AspNetCore/User/ICurrentUser.cs
  - ../Birko.Security.AspNetCore/User/ResolvedPermissionsCurrentUser.cs
  - ../Birko.Security.AzureKeyVault/AzureKeyVaultSecretProvider.cs
  - ../Birko.Security.AzureKeyVault/AzureKeyVaultSettings.cs
  - ../Birko.Security.BCrypt/Hashing/BCryptPasswordHasher.cs
  - ../Birko.Security.Grants.AspNetCore/Authorization/GrantAwareUserPermissionResolver.cs
  - ../Birko.Security.Grants.AspNetCore/Authorization/RequireGrantEndpointFilter.cs
  - ../Birko.Security.Grants.AspNetCore/Authorization/UserPermissionResolverAdminSource.cs
  - ../Birko.Security.Grants.AspNetCore/Extensions/GrantEndpointExtensions.cs
  - ../Birko.Security.Grants.AspNetCore/Extensions/GrantServiceExtensions.cs
  - ../Birko.Security.Grants.AspNetCore/GrantsAspNetCoreOptions.cs
  - ../Birko.Security.Grants.Stores/FactoryGrantStores.cs
  - ../Birko.Security.Grants.Stores/ForwardingAsyncBulkStore.cs
  - ../Birko.Security.Grants.Stores/GrantStoreIndexes.cs
  - ../Birko.Security.Grants.Stores/GrantStoresServiceCollectionExtensions.cs
  - ../Birko.Security.Grants/GrantConfigurationException.cs
  - ../Birko.Security.Grants/GrantErrorCodes.cs
  - ../Birko.Security.Grants/GrantOptions.cs
  - ../Birko.Security.Grants/GrantRefusedException.cs
  - ../Birko.Security.Grants/GrantRoleTable.cs
  - ../Birko.Security.Grants/GrantSignInOptions.cs
  - ../Birko.Security.Grants/Internal/KeyedLock.cs
  - ../Birko.Security.Grants/Internal/TokenHasher.cs
  - ../Birko.Security.Grants/Models/Invitation.cs
  - ../Birko.Security.Grants/Models/ResourceGrant.cs
  - ../Birko.Security.Grants/ResourceVisibility.cs
  - ../Birko.Security.Grants/Services/AdminGrantService.cs
  - ../Birko.Security.Grants/Services/BootstrapAdminGrantSource.cs
  - ../Birko.Security.Grants/Services/GrantService.cs
  - ../Birko.Security.Grants/Services/GrantSignInService.cs
  - ../Birko.Security.Grants/Services/GrantedResources.cs
  - ../Birko.Security.Grants/Services/IAdminGrantService.cs
  - ../Birko.Security.Grants/Services/IGrantAdminSource.cs
  - ../Birko.Security.Grants/Services/IGrantService.cs
  - ../Birko.Security.Grants/Services/IGrantSignInService.cs
  - ../Birko.Security.Grants/Services/IInvitationService.cs
  - ../Birko.Security.Grants/Services/InvitationService.cs
  - ../Birko.Security.Grants/Services/StaleGrantDetector.cs
  - ../Birko.Security.Grants/Stores/GrantPredicates.cs
  - ../Birko.Security.Grants/Stores/IInvitationStore.cs
  - ../Birko.Security.Grants/Stores/IResourceGrantStore.cs
  - ../Birko.Security.Jwt/JwtTokenProvider.cs
  - ../Birko.Security.Jwt/OpenIdConnect/HttpOidcSigningKeySource.cs
  - ../Birko.Security.Jwt/OpenIdConnect/IOidcIdTokenVerifier.cs
  - ../Birko.Security.Jwt/OpenIdConnect/IOidcSigningKeySource.cs
  - ../Birko.Security.Jwt/OpenIdConnect/OidcIdTokenVerifier.cs
  - ../Birko.Security.Jwt/OpenIdConnect/OidcProviderOptions.cs
  - ../Birko.Security.Jwt/OpenIdConnect/OidcVerificationResult.cs
  - ../Birko.Security.Vault.Configuration/LocalVaultConfigurationExtensions.cs
  - ../Birko.Security.Vault.Configuration/LocalVaultConfigurationProvider.cs
  - ../Birko.Security.Vault.Configuration/LocalVaultConfigurationSource.cs
  - ../Birko.Security.Vault.Configuration/LocalVaultOptions.cs
  - ../Birko.Security.Vault.Configuration/SecretConfigurationExtensions.cs
  - ../Birko.Security.Vault.Configuration/SecretConfigurationProvider.cs
  - ../Birko.Security.Vault.Configuration/SecretConfigurationSource.cs
  - ../Birko.Security.Vault/VaultSecretProvider.cs
  - ../Birko.Security.Vault/VaultSettings.cs
  - ../Birko.Security/Authentication/AuthenticationConfiguration.cs
  - ../Birko.Security/Authentication/AuthenticationService.cs
  - ../Birko.Security/Authentication/TokenBinding.cs
  - ../Birko.Security/Authentication/TrustedProxyList.cs
  - ../Birko.Security/Authentication/TrustedProxyParsing.cs
  - ../Birko.Security/Authentication/TrustedProxySettings.cs
  - ../Birko.Security/Authorization/IRoleProvider.cs
  - ../Birko.Security/Core/IEncryptionProvider.cs
  - ../Birko.Security/Core/IPasswordHasher.cs
  - ../Birko.Security/Core/ISecretProvider.cs
  - ../Birko.Security/Core/ITokenProvider.cs
  - ../Birko.Security/Core/InMemorySecretProvider.cs
  - ../Birko.Security/Encryption/AesEncryptionProvider.cs
  - ../Birko.Security/Encryption/FieldCipher.cs
  - ../Birko.Security/Hashing/Pbkdf2PasswordHasher.cs
# source-commits: omitted — every source is inside this repo, so `generated-at` covers them (regen step 5c).
shaped-by: [FEATURE-014, FEATURE-026, FEATURE-027]
# Evidence pass 2026-12-23 over 706 feature-linked tasks: 565 resolved, 141 did not (no reachable commit whose subject
# leads with the id, the state gate, or a collided id: TASK-554, 597 and 812 each named two tasks). A consumer's own id ("Symbio TASK-819") is not evidence. Earlier entries kept append-only.
shaped-by-derived: true
shaped-by-unresolved: 141
---
# Hashing, encryption, tokens, secrets and permission enforcement

## Purpose

This capability is the framework's security substrate. It answers six questions for any Birko-based
application: how a password is stored and checked, how bytes are encrypted at rest, how a caller proves
who they are (an internally minted JWT, an externally issued OpenID Connect id token, or a static
pre-shared token bound to an IP), where secrets come from (HashiCorp Vault, Azure Key Vault, or any other
`ISecretProvider` — optionally projected straight into `IConfiguration`), how an authenticated caller's
permissions are read and enforced on an endpoint, and — through `Birko.Security.Grants` — which role a user
holds on one particular resource, who may share it, and how an invitation or a bootstrap identity turns into
such a grant at sign-in. Around those it carries the HTTP layer over grants (`Birko.Security.Grants.AspNetCore`:
`RequireGrant`, grant-aware permission resolution), the one owner-or-admin rule for owned data (`OwnerAccess`),
and the static-token adapters the REST, SOAP, SSE and WebSocket transports authenticate through.

Consumers are ASP.NET Core applications (via `AddBirkoSecurity` / `AddBirkoJwtBearer` / `RequirePermission`),
console and worker processes (the hashers, the encryption provider, the token provider and the secret
providers carry no ASP.NET Core dependency), and the multi-tenant machinery, which reads the
`tenant_id` claim through `ICurrentUser` and through `BirkoSecurityOptions`.

## Requirements

### Requirement: PBKDF2 password hashes are self-describing

The system SHALL produce, from `Pbkdf2PasswordHasher.Hash`, a single string of exactly four
colon-separated segments — `PBKDF2-SHA512:{iterations}:{base64 16-byte salt}:{base64 32-byte hash}` —
using a per-call cryptographically random salt, `Rfc2898DeriveBytes.Pbkdf2` with `HashAlgorithmName.SHA512`,
and the iteration count the hasher was constructed with (default 600,000). The system SHALL reject a
construction-time iteration count below 10,000 with `ArgumentOutOfRangeException`, and SHALL throw
`ArgumentNullException` for a null password.

#### Scenario: Default hashing

- **Given** a `Pbkdf2PasswordHasher()` constructed with no arguments
- **When** `Hash("correct horse")` is called
- **Then** the result splits on `:` into 4 parts, part 0 is `PBKDF2-SHA512`, part 1 is `600000`, part 2 decodes to 16 bytes and part 3 decodes to 32 bytes

#### Scenario: Two hashes of the same password differ

- **Given** a `Pbkdf2PasswordHasher`
- **When** `Hash("p")` is called twice
- **Then** the two returned strings are not equal, because a fresh `RandomNumberGenerator.GetBytes(16)` salt is drawn each call

#### Scenario: Iteration floor enforced at construction

- **Given** a caller wanting a fast hasher
- **When** `new Pbkdf2PasswordHasher(9_999)` is constructed
- **Then** `ArgumentOutOfRangeException` is thrown with the message "Iterations must be at least 10,000"

### Requirement: PBKDF2 verification is total and fails closed on any malformed stored string

The system SHALL make `Pbkdf2PasswordHasher.Verify` return `false` — never throw — for any non-null stored
string that is not a well-formed hash of this format, and SHALL make that judgement **before** any
comparison is attempted. A stored string is well-formed only when it has exactly 4 colon-separated
segments, an algorithm tag of `PBKDF2-SHA512`, an iteration segment that parses as an `int` greater than
zero and no greater than the larger of 10,000,000 and the hasher's own configured count, salt and hash segments that are both valid Base64 (the `FormatException` is caught), a salt that
decodes to at least one byte, and a hash that decodes to exactly `HashSize` (32) bytes. The system SHALL
compare the recomputed and stored hashes with `CryptographicOperations.FixedTimeEquals`, and SHALL throw
`ArgumentNullException` when either argument is null.

`Hash` never emits a malformed shape, so reaching these guards takes a truncated column, a column defaulted
to `''`, or a half-finished migration — none of which is treated as a reason to succeed.

#### Scenario: Truncated database column

- **Given** a stored value `"PBKDF2-SHA512:600000:not-base64!:alsonot"`
- **When** `Verify("p", stored)` is called
- **Then** it returns `false` rather than throwing `FormatException`

#### Scenario: Foreign hash format

- **Given** a stored value produced by BCrypt, `"$2a$12$……"`
- **When** `Verify("p", stored)` is called
- **Then** it returns `false` (the segment count / algorithm tag guard fails first)

#### Scenario: Null arguments are programming errors, not verification failures

- **Given** any hasher
- **When** `Verify(null!, "…")` or `Verify("p", null!)` is called
- **Then** `ArgumentNullException` is thrown

#### Scenario: Non-positive iteration count in the stored hash

- **Given** a stored value `"PBKDF2-SHA512:0:{valid base64 salt}:{valid base64 hash}"`, or the same with `-1`
- **When** `Verify("p", stored)` is called
- **Then** it returns `false` and nothing is thrown; the `iterations <= 0` guard rejects the value before `Rfc2898DeriveBytes.Pbkdf2` can raise `ArgumentOutOfRangeException` out of the login path

#### Scenario: Stored iteration count above the ceiling

- **Given** a hasher constructed with the default 600,000 iterations and a stored value `"PBKDF2-SHA512:2147483647:{valid base64 salt}:{valid base64 hash}"`
- **When** `Verify("p", stored)` is called
- **Then** it returns `false` without deriving a key, because the count exceeds `Math.Max(10_000_000, 600_000)`; a hasher constructed with 20,000,000 iterations would still verify a hash stored at 20,000,000

#### Scenario: Empty salt and hash segments are rejected

- **Given** a stored value `"PBKDF2-SHA512:600000::"`, as left by a truncated column or a half-finished migration
- **When** `Verify(anyPassword, stored)` is called
- **Then** it returns `false` for every password — the empty salt and the 0-byte hash each fail the well-formedness guard, so no zero-length key is derived and `FixedTimeEquals` is never reached

#### Scenario: Empty salt with an otherwise genuine hash

- **Given** a genuine stored value whose salt segment has been blanked
- **When** `Verify(correctPassword, stored)` is called
- **Then** it returns `false`, because an unsalted column is not verifiable

### Requirement: PBKDF2 verification derives its key length from the algorithm, not from the stored value

The system SHALL recompute the candidate hash at a length of `HashSize` (32) bytes — the algorithm's own
output size — and SHALL reject any stored hash segment whose decoded length differs, in either direction.
The iteration count, by contrast, is taken from the stored string rather than from the hasher's own
configuration, so hashes written under an older iteration count remain verifiable. There is no
verification-time iteration minimum: a stored hash whose iteration segment is far below the constructor's
10,000 floor still verifies successfully. The upgrade path is `NeedsRehash` (part of `IPasswordHasher`), which
SHALL return `true` for a stored value that does not have 4 segments, an algorithm tag of `PBKDF2-SHA512` and an
iteration segment that parses as an `int`, or whose iteration count is lower than the hasher's own; `false`
otherwise; and SHALL throw `ArgumentNullException` for null. There is a verification-time maximum (see the
well-formedness rule above), so a stored count cannot make one login attempt cost hours of CPU.

Because PBKDF2 output is prefix-stable, deriving to `storedHash.Length` would let a truncated column decide
how many bytes were compared — a 1-byte segment would match an arbitrary password roughly 1 in 256, and a
0-byte segment would match every password. Pinning the length to the algorithm removes that entire class.

#### Scenario: Legacy weak hash still verifies

- **Given** a stored value `"PBKDF2-SHA512:10000:{salt}:{hash}"` written by an older deployment, and a hasher constructed with 600,000 iterations
- **When** `Verify(correctPassword, stored)` is called
- **Then** it returns `true`, because the 10,000 from the stored string is used for the recomputation
- **And** `NeedsRehash(stored)` returns `true`, so the caller can replace it with `Hash(correctPassword)`

#### Scenario: Foreign format needs a rehash

- **Given** a `Pbkdf2PasswordHasher` and a stored BCrypt `$2a$12$…` hash
- **When** `NeedsRehash(stored)` is called
- **Then** it returns `true`

#### Scenario: Truncated hash segment rejected even for the correct password

- **Given** a genuine stored value whose hash segment has been truncated to 1, 4, 16 or 31 bytes
- **When** `Verify(correctPassword, stored)` is called
- **Then** it returns `false`, although the truncated segment is byte-for-byte the prefix the correct password derives to

#### Scenario: Over-long hash segment rejected

- **Given** a stored value whose hash segment decodes to 64 bytes
- **When** `Verify(correctPassword, stored)` is called
- **Then** it returns `false`; the length is pinned to 32 in both directions, not merely required to be non-empty

### Requirement: BCrypt hashing emits the standard modular crypt format with a bounded work factor

The system SHALL make `BCryptPasswordHasher.Hash` return a 60-character `$2a${cost:D2}${22-char salt}{31-char digest}`
string, where the salt is 16 random bytes in the BCrypt-Base64 alphabet and the digest is the 23-byte
EksBlowfish output. The system SHALL reject a work factor outside `MinWorkFactor` (4) … `MaxWorkFactor` (31)
at construction with `ArgumentOutOfRangeException`, and SHALL default to `DefaultWorkFactor` (12).

#### Scenario: Default work factor is encoded in the hash

- **Given** a `BCryptPasswordHasher()` with no arguments
- **When** `Hash("secret")` is called
- **Then** the result is 60 characters long and starts with `$2a$12$`

#### Scenario: Work factor out of range

- **Given** a caller passing 32
- **When** `new BCryptPasswordHasher(32)` is constructed
- **Then** `ArgumentOutOfRangeException` is thrown

### Requirement: BCrypt verification accepts $2a$, $2b$ and $2y$ and rejects anything malformed

The system SHALL accept, in `Verify`, only a 60-character string with `$` at indices 0, 3 and 6, `2` at index 1,
`a`, `b` or `y` at index 2 (`$2y$` is PHP's name for `$2b$`), two ASCII digits at indices 4–5 whose value lies
within `MinWorkFactor` (4) … `MaxWorkFactor` (31), and every character in indices 7…59 drawn from the BCrypt-Base64
alphabet `./A-Za-z0-9`; anything else SHALL return `false` without reaching the decoder. A well-shaped hash whose
stored cost exceeds the larger of `MaxStoredWorkFactor` (16) and the hasher's configured work factor SHALL also
return `false`, before any key schedule is run. The system SHALL re-hash the
candidate against the stored 29-character salt prefix and compare with
`CryptographicOperations.FixedTimeEquals` over the UTF-8 bytes of the two full hash strings.

A shaped hash whose cost does not parse (`$2a$ab$…`) or parses outside the range (`$2a$99$…`) is therefore
answered `false` by the shape guard, never by an exception out of `HashPassword`; `NeedsRehash` on the same
input answers `true`.

#### Scenario: Hash from another implementation tagged $2b$

- **Given** a valid 60-character `$2b$12$…` hash produced elsewhere
- **When** `Verify(correctPassword, hash)` is called
- **Then** it returns `true` (inputs are capped at 72 bytes, so `$2a$` and `$2b$` hash identically)

#### Scenario: Hash tagged $2y$ by PHP

- **Given** a valid 60-character `$2y$10$…` hash of the correct password
- **When** `Verify(correctPassword, hash)` is called
- **Then** it returns `true`

#### Scenario: Stored cost above the ceiling

- **Given** a hasher with the default work factor 12 and a well-shaped stored hash reading `$2a$31$…`
- **When** `Verify("p", hash)` is called
- **Then** it returns `false` immediately, without running 2^31 key schedules; a hasher configured with work factor 18 would still verify a hash stored at cost 18

#### Scenario: Shaped-but-corrupt hash

- **Given** a 60-character string whose salt region contains `!`, which is outside the BCrypt-Base64 alphabet
- **When** `Verify("p", hash)` is called
- **Then** it returns `false`; `DecodeBCryptBase64` is never reached, so no silent garbage-salt decode occurs

#### Scenario: Wrong length

- **Given** a 59-character truncated hash
- **When** `Verify("p", hash)` is called
- **Then** it returns `false`

#### Scenario: Shaped hash whose cost is out of range

- **Given** a 60-character in-alphabet hash reading `$2a$99$…`
- **When** `Verify("p", hash)` is called
- **Then** it returns `false` and nothing is thrown — the shape guard rejects the cost before `HashPassword` is reached

#### Scenario: Shaped hash whose cost is not two digits

- **Given** a 60-character in-alphabet hash reading `$2a$ab$…`
- **When** `Verify("p", hash)` is called
- **Then** it returns `false`

### Requirement: BCrypt truncates the password at 72 bytes including its NUL terminator

The system SHALL encode the password as UTF-8 with a trailing `"\0"` appended and, if the result exceeds
72 bytes, SHALL copy only the first 72 bytes. Two passwords that agree on the first 71 UTF-8 bytes therefore
produce identical hashes and verify interchangeably.

#### Scenario: Long passwords collide past the cap

- **Given** `a` repeated 71 times, forming `p1`, and `p1 + "X"`, forming `p2`
- **When** `Verify(p2, Hash(p1))` is called
- **Then** it returns `true`, because both are truncated to the same 72 bytes

### Requirement: BCrypt reports when a stored hash was made with a weaker work factor

The system SHALL make `NeedsRehash` (part of `IPasswordHasher`) return `true` when the stored hash is not a valid
BCrypt hash, when its cost digits do not parse, or when the parsed cost is lower than the hasher's configured work
factor; and `false` when the parsed cost is greater than or equal to it — including a cost above the stored-cost
ceiling, which `Verify` never accepts.

#### Scenario: Cost upgrade needed

- **Given** a hasher configured with work factor 12 and a stored `$2a$10$…` hash
- **When** `NeedsRehash(stored)` is called
- **Then** it returns `true`

#### Scenario: Unparseable input is treated as needing a rehash

- **Given** a hasher configured with work factor 12 and a stored value `"not-a-hash"`
- **When** `NeedsRehash(stored)` is called
- **Then** it returns `true`

### Requirement: AES-256-GCM encryption emits a self-contained nonce/tag/ciphertext envelope

The system SHALL, in `AesEncryptionProvider.Encrypt`, draw a fresh 12-byte nonce per call, produce a
16-byte authentication tag, and return `[12-byte nonce][16-byte tag][ciphertext]` — so the output is exactly
28 bytes longer than the plaintext. The system SHALL require a key of exactly 32 bytes, throwing
`ArgumentNullException` for a null key and `ArgumentException` for any other length, and SHALL throw
`ArgumentNullException` for null data before its length is read. `GenerateKey()` SHALL return 32
cryptographically random bytes, and the instance `CreateKey()` — the `IEncryptionProvider` member, so a caller
holding only the interface can make a key — SHALL return the same.

#### Scenario: Round trip

- **Given** a 32-byte key from `AesEncryptionProvider.GenerateKey()` and a 10-byte plaintext
- **When** `Decrypt(Encrypt(data, key), key)` is called
- **Then** the original 10 bytes are returned, and the intermediate ciphertext was 38 bytes

#### Scenario: Wrong key length

- **Given** a 16-byte key
- **When** `Encrypt(data, key)` is called
- **Then** `ArgumentException` is thrown naming the `key` parameter and stating 32 bytes are required

#### Scenario: String helpers are Base64 over the same envelope

- **Given** a 32-byte key
- **When** `DecryptString(EncryptString("čšž", key), key)` is called
- **Then** `"čšž"` is returned (UTF-8 in, Base64 out)

### Requirement: AES decryption fails closed on short or tampered input

The system SHALL throw `CryptographicException("Encrypted data is too short.")` when the input is shorter
than 28 bytes, and SHALL let `AesGcm.Decrypt`'s own authentication failure propagate when the tag does not
match the ciphertext, nonce or key. `DecryptString` SHALL throw `FormatException` for a non-Base64 input.

#### Scenario: Envelope too short to contain nonce and tag

- **Given** a 20-byte buffer
- **When** `Decrypt(buffer, key)` is called
- **Then** `CryptographicException` is thrown with "Encrypted data is too short."

#### Scenario: Flipped ciphertext byte

- **Given** a valid envelope with one ciphertext byte inverted
- **When** `Decrypt(tampered, key)` is called
- **Then** `AesGcm` raises a `CryptographicException` for the failed tag check and no plaintext is returned

#### Scenario: Decryption under the wrong key

- **Given** an envelope produced under key A
- **When** `Decrypt(envelope, keyB)` is called
- **Then** the tag check fails and `CryptographicException` propagates

### Requirement: A field cipher derives its keys, names them, and binds each value to its context

The system SHALL provide `FieldCipher` (TASK-532) that encrypts a field value with AES-256-GCM under a key derived by
`HKDF-SHA256(master, info: "Birko.FieldCipher/v1/" + keyId)` and emits `bfc1:{keyId}:{base64url(nonce ‖ ciphertext ‖
tag)}`, authenticating the header `bfc1:{keyId}`, a zero byte and the caller's associated data. It SHALL encrypt under
`CurrentKeyId` and decrypt under the key id in the envelope, SHALL refuse at construction a current key id with no
master and any master shorter than 32 bytes, and `FromSecretProviderAsync` SHALL throw `InvalidOperationException`
for a listed master secret that is missing, empty or not base64, with no fallback value.

#### Scenario: A value copied to another row

- **Given** a value encrypted with associated data `provider-config/row-1/apiKey`
- **When** it is decrypted with `provider-config/row-2/apiKey`
- **Then** `CryptographicException` is thrown

#### Scenario: Rotation

- **Given** values encrypted under key id `a`, and a cipher holding `a` and `b` with `b` current
- **When** an old value is decrypted and re-encrypted
- **Then** it reads back, `NeedsReencryption` is true before and false after, and the new envelope names `b`

#### Scenario: A relabelled or unknown key id

- **Given** an envelope whose key id is changed to another key the cipher holds, or to one it does not hold
- **When** it is decrypted
- **Then** `CryptographicException` is thrown (the header is authenticated; the unknown id is named)

### Requirement: JWT generation signs with HMAC-SHA256 and supplies jti and iat

The system SHALL make `JwtTokenProvider.GenerateToken` sign with `SecurityAlgorithms.HmacSha256` over
`SymmetricSecurityKey(UTF8(Secret))`, project every entry of the supplied claim dictionary into exactly one
JWT claim, and additionally add a random `jti` (`Guid.NewGuid()`) and an `iat` (`ClaimValueTypes.Integer64`)
when the caller did not supply those keys. The system SHALL read the clock exactly once per call
(`IDateTimeProvider.OffsetUtcNow`, defaulting to `SystemDateTimeProvider`) so that `iat` and `exp` derive
from one instant, and SHALL set `exp` to `now + ExpirationMinutes`. `TokenResult.ExpiresAt` SHALL be that
same UTC instant, and `TokenResult.RefreshToken` SHALL be left null.

#### Scenario: Standard claims added

- **Given** a provider with a valid secret and `ExpirationMinutes = 60`
- **When** `GenerateToken(new Dictionary<string,string> { ["sub"] = "…" })` is called
- **Then** the emitted token carries `sub`, a generated `jti` and a generated `iat`, and `ExpiresAt` is 60 minutes after the single clock read

#### Scenario: Caller-supplied jti wins

- **Given** a claim dictionary that already contains a `jti` entry
- **When** `GenerateToken` is called
- **Then** no second `jti` is added

#### Scenario: Null claims dictionary

- **Given** a valid provider
- **When** `GenerateToken(null!)` is called
- **Then** `ArgumentNullException` is thrown before any signing work

#### Scenario: Secret is required on the constructor and on every per-call override

- **Given** a provider constructed with a valid secret
- **When** `GenerateToken(claims, new TokenOptions { Secret = "" })` is called
- **Then** `ArgumentException("Secret must be provided.")` is thrown rather than an opaque signing failure

### Requirement: JWT validation requires an issuer and audience, and returns a result object for every token failure

The system SHALL make `JwtTokenProvider.ValidateToken` validate the signing key, the algorithm (`ValidAlgorithms`
is `HS256` only, the one `GenerateToken` signs with), the lifetime (with a fixed
one-minute `ClockSkew`), and **always** the issuer and audience against `TokenOptions.Issuer` /
`TokenOptions.Audience`. A `TokenOptions` (the default or a per-call override) whose `Issuer` or `Audience` is
null or whitespace SHALL be refused before any validation with
`ArgumentException("Issuer and Audience must be provided to validate a token.")` — a configuration error,
thrown like the missing-secret one, not a `Failure` result. The constructor does not check them, so the
refusal surfaces at the first `ValidateToken`, while `GenerateToken` still mints tokens without them.

For every failure of the token itself the system SHALL return `TokenValidationResult.Failure` with a
categorised message: `"Token has expired."` for `SecurityTokenExpiredException`,
`"Token validation failed: {message}"` for any other `SecurityTokenException`, and
`"Unexpected error: {message}"` for anything else. On success it SHALL group the principal's claims by type
(ordinal) and keep every distinct value of each type in token order: `ClaimValues` holds them as a list per
type, and `Claims` holds one string per type with the values joined by `';'`.

#### Scenario: Expired token

- **Given** a token whose `exp` is more than one minute in the past
- **When** `ValidateToken(token)` is called
- **Then** `IsValid` is false and `Error` is exactly `"Token has expired."`

#### Scenario: Garbage input

- **Given** the string `"not.a.jwt"`
- **When** `ValidateToken` is called
- **Then** a `Failure` result is returned; no exception escapes

#### Scenario: Issuer or audience unconfigured

- **Given** `TokenOptions` with `Secret` set and `Issuer`/`Audience` left empty
- **When** `ValidateToken(token)` is called with any token
- **Then** `ArgumentException("Issuer and Audience must be provided to validate a token.")` is thrown and no token is accepted whatever issuer it names

#### Scenario: Token from another issuer

- **Given** `TokenOptions` with `Issuer = "A"` and `Audience = "A"`
- **When** a token signed with the same secret but bearing `iss: "B"` is validated
- **Then** a `"Token validation failed: …"` failure is returned

#### Scenario: Same secret, another HMAC algorithm

- **Given** a token signed HS512 with the provider's own secret, issuer and audience
- **When** `ValidateToken(token)` is called
- **Then** a `"Token validation failed: …"` failure is returned

#### Scenario: Repeated claim types are kept

- **Given** a valid token carrying two `role` claims, `"admin"` and `"auditor"`
- **When** `ValidateToken` is called
- **Then** `IsValid` is true, `ClaimValues["role"]` is `["admin", "auditor"]` and `Claims["role"]` is `"admin;auditor"`

#### Scenario: A single-valued success result

- **Given** a caller building `TokenValidationResult.Success(dictionary)` from a `string → string` dictionary
- **When** `ClaimValues` is read
- **Then** each key maps to a one-element list holding its value

### Requirement: Refresh tokens are opaque random strings

The system SHALL make `GenerateRefreshToken` return the Base64 encoding of 32 bytes from
`RandomNumberGenerator`, carrying no claims and no expiry — expiry is the caller's responsibility, guided by
`TokenOptions.RefreshExpirationDays` (default 7), which the provider itself never reads.

#### Scenario: Opaque, non-repeating

- **Given** a provider
- **When** `GenerateRefreshToken()` is called twice
- **Then** two different 44-character Base64 strings are returned and neither parses as a JWT

### Requirement: Structured token claims are joined into single claim values

The system SHALL make `TokenServiceAdapter.GenerateAccessToken` emit the registered JWT claim `sub`
(`JwtClaimNames.UserId`) for `TokenRequest.UserGuid` and `email` (`JwtClaimNames.Email`) for `TokenRequest.Email`, the
configured `ClaimMappingOptions.TenantGuidClaim` only when `TenantGuid` has a value, and — because `ITokenProvider`
takes a single-valued dictionary — the roles and permissions sets as **one** claim each whose value is the
members joined by `';'`, emitted only when the set is non-empty. Before building any claim it SHALL throw
`ArgumentNullException` for a null request, `ArgumentException` for a null or empty `Email`, and `ArgumentException`
for any role or permission containing `','` or `';'` (the readers split on those, so such a value would not round-trip).
The constructor SHALL throw `ArgumentNullException` for a null token provider or options. `ValidateToken` SHALL invert
this, reading the user id from `ClaimTypes.NameIdentifier` or else `sub`, and the email from `ClaimTypes.Email` or
else `email` (the JWT handler maps the registered names inbound), splitting the role and permission claim values on
`';'` with `RemoveEmptyEntries`, parsing `UserGuid` and `TenantGuid` with `Guid.TryParse` (null when absent or
unparseable), and returning `new TokenValidationInfo(false)` — all other fields null — when the underlying validation
failed.

#### Scenario: Multi-valued permissions survive a round trip

- **Given** a `TokenRequest` with permissions `{ "users:read", "users:write" }`
- **When** the token is generated and then passed to `ValidateToken`
- **Then** exactly one permission claim was written with the value `"users:read;users:write"`, and the returned `Permissions` set has both members

#### Scenario: Unparseable user id

- **Given** a validated token whose `ClaimTypes.NameIdentifier` claim is `"abc"`
- **When** `ValidateToken` is called
- **Then** `IsValid` is true but `UserGuid` is null

#### Scenario: A permission holding a separator

- **Given** a `TokenRequest` with permissions `{ "a,b" }`
- **When** `GenerateAccessToken` is called
- **Then** `ArgumentException` is thrown and no token is minted

#### Scenario: Registered claim names on the wire

- **Given** a `TokenRequest` for user G with email `u@x`
- **When** the token is generated
- **Then** its payload carries `sub = G` and `email = u@x`, not the `ClaimTypes` URIs, and `ValidateToken` reads both back

#### Scenario: Invalid token yields an all-null info

- **Given** an expired token
- **When** `ValidateToken` is called
- **Then** `TokenValidationInfo.IsValid` is false and `Roles`/`Permissions` are null (not empty sets)

### Requirement: The current user is projected from configurable claim types

The system SHALL resolve `ICurrentUser` from `IHttpContextAccessor.HttpContext?.User` using
`ClaimMappingOptions` — `UserIdClaim` (default `ClaimTypes.NameIdentifier`), `EmailClaim` (default
`ClaimTypes.Email`), `TenantGuidClaim` (default `"tenant_id"`), `RoleClaim` (default `ClaimTypes.Role`) and
`PermissionClaim` (default `"permission"`). `UserGuid` and `TenantGuid` SHALL be null when the claim is absent
or fails `Guid.TryParse`. `IsAuthenticated` SHALL be false when there is no `HttpContext`, no identity, or an
unauthenticated identity. `GetClaim` SHALL return the first value of an arbitrary claim type, or null.
`Subject` SHALL be the raw value of the `UserIdClaim` claim when it is non-empty, unchanged (not parsed or reformatted),
else `UserGuid` in `"D"` form, else null, on both `ClaimsCurrentUser` and `ResolvedPermissionsCurrentUser`; the
interface's default body is `UserGuid` in `"D"` form (TASK-1035).

#### Scenario: No ambient HttpContext

- **Given** a `ClaimsCurrentUser` whose accessor returns a null `HttpContext`
- **When** `IsAuthenticated`, `UserGuid` and `Permissions` are read
- **Then** they are `false`, `null` and an empty set respectively — no `NullReferenceException`

#### Scenario: Malformed tenant claim

- **Given** a principal with `tenant_id = "not-a-guid"`
- **When** `TenantGuid` is read
- **Then** it is null

#### Scenario: A subject that is not a Guid

- **Given** a principal whose user-id claim is `"github:4242"`
- **When** `UserGuid` and `Subject` are read
- **Then** `UserGuid` is null and `Subject` is `"github:4242"`

### Requirement: Role and permission claim values are split on both ',' and ';'

The system SHALL make `ClaimsCurrentUser.Roles` and `.Permissions` collect **all** claims of the configured
type, split each value on both `','` and `';'` with `RemoveEmptyEntries | TrimEntries`, and return the union
as a set. Multiple same-named claims and a single joined claim are therefore equivalent to a reader. A permission
claim value SHALL also be split on spaces when `ClaimMappingOptions.SplitPermissionsOnSpace` is true, or, when it is
null (the default), when `PermissionClaim` is `"scope"` (RFC 6749 §3.3 forbids spaces inside a scope token) (TASK-520).
When a `BirkoSecurityOptions` with `WildcardPermissionEnabled = false` was supplied to the constructor (as
`AddBirkoSecurity` registers it), the wildcard `"*"` (`WildcardPermission.Value`) SHALL be removed from the returned
`Permissions` set (`WildcardPermission.Apply(permissions, principal, options)`); with no options, or the option true,
it is kept. It SHALL also be kept for the loopback bypass principal (identity `AuthenticationType` equal to
`LoopbackBypass.AuthenticationType`), whose `"*"` Birko grants itself rather than reading it from the host's data
(TASK-823).

#### Scenario: A space-delimited scope reads as separate permissions

- **Given** `PermissionClaim = "scope"` and a claim `"projects:read runs:write"`
- **When** `Permissions` is read
- **Then** the set is `{ "projects:read", "runs:write" }`

#### Scenario: Other permission claims are not split on spaces by default

- **Given** the default `PermissionClaim` and a claim `"a b"`
- **When** `Permissions` is read
- **Then** the set is `{ "a b" }`

#### Scenario: Superadmin wildcard inside a joined value

- **Given** a single permission claim with the value `"*,users:user:read, users:user:write"`
- **When** `Permissions` is read
- **Then** the set contains `"*"`, `"users:user:read"` and `"users:user:write"` (whitespace trimmed)

#### Scenario: Wildcard switched off

- **Given** `BirkoSecurityOptions.WildcardPermissionEnabled = false` and the same claim
- **When** `Permissions` is read
- **Then** the set is `{ "users:user:read", "users:user:write" }` — `"*"` is left out, so no reader of `ICurrentUser.Permissions` sees it

#### Scenario: The loopback bypass principal keeps the wildcard

- **Given** `BirkoSecurityOptions.WildcardPermissionEnabled = false` and a principal whose identity's `AuthenticationType` is `LoopbackBypass.AuthenticationType`, carrying the permission claim `"*"`
- **When** `ClaimsCurrentUser.Permissions` is read
- **Then** the set contains `"*"`

#### Scenario: Repeated claims

- **Given** two `permission` claims, `"a"` and `"b"`
- **When** `Permissions` is read
- **Then** the set is `{ "a", "b" }`

### Requirement: Permissions may instead be resolved per request and read from HttpContext.Items

The system SHALL provide `ResolvedPermissionsCurrentUser`, which reads `UserGuid`, `Email` and `TenantGuid`
from claims exactly as `ClaimsCurrentUser` does, but takes `Permissions` **only** from
`HttpContext.Items["birko:resolved-permissions"]`, falling back to an empty set when the item is absent or
not an `IReadOnlySet<string>` — claim-borne permissions are ignored entirely on this path. It SHALL NOT filter the
set itself (it takes no `BirkoSecurityOptions`): `WildcardPermissionEnabled` is applied by
`PermissionResolutionMiddleware` when it fills the slot, the one place that knows whether a `"*"` came from the host's
resolver or was granted by Birko (TASK-823).
`Roles` SHALL prefer `HttpContext.Items["birko:resolved-roles"]` and fall back to the role claims (split on `','`/`';'`).

#### Scenario: Middleware did not run

- **Given** `ResolvedPermissionsCurrentUser` on a request where `PermissionResolutionMiddleware` was not registered, and a token carrying `permission` claims
- **When** `Permissions` is read
- **Then** an empty set is returned and the token's permission claims are not consulted

#### Scenario: Roles fall back to claims

- **Given** a request where the resolver returned no roles item but the principal has `role = "Admin;Auditor"`
- **When** `Roles` is read
- **Then** the set is `{ "Admin", "Auditor" }`

### Requirement: Permission resolution runs only for an authenticated, identifiable caller, never for the loopback bypass

When the principal's identity `AuthenticationType` is `LoopbackBypass.AuthenticationType`, the system SHALL make
`PermissionResolutionMiddleware.InvokeAsync` ask the resolver nothing: it SHALL store the principal's own claim values of
the configured `PermissionClaim` (the bypass's `"*"`) under `ItemsKey` and an empty set under `RolesItemsKey`, without
applying `WildcardPermissionEnabled` — the bypass principal is Birko's own, not a user the host's resolver knows (its id
is `Guid.Empty`), and its `"*"` is kept (TASK-823, TASK-824). Otherwise the system SHALL make it call `IUserPermissionResolver.GetAsync`
and `GetRolesAsync` — storing their results under `ItemsKey` and `RolesItemsKey` — only when
`context.User?.Identity?.IsAuthenticated == true` **and** the configured `UserIdClaim` value parses as a
`Guid`. The tenant argument SHALL be the parsed `TenantGuidClaim`, coerced to `null` when it is absent,
unparseable, or `Guid.Empty`. A resolver that returns null from either call SHALL fail the request with
`InvalidOperationException` naming the resolver type and the method, rather than storing null (which the current user
would read as "no permissions"). Before storing the permissions, the middleware SHALL remove `"*"` from them when the
`BirkoSecurityOptions` resolved from `context.RequestServices` has `WildcardPermissionEnabled = false` — a `"*"` from
the host's resolver is not superadmin — unless the resolver implements the marker `IAppliesWildcardOption`, whose
answer is stored as it is because it applies the option to the host data itself (TASK-823). Otherwise the middleware SHALL always invoke the next delegate, whether or not it
resolved anything; its constructor SHALL throw `ArgumentNullException` for a null next delegate.

#### Scenario: Anonymous request

- **Given** an unauthenticated request
- **When** the middleware runs
- **Then** no resolver call is made, neither `HttpContext.Items` key is set, and the pipeline continues

#### Scenario: Empty tenant claim is not a tenant

- **Given** an authenticated principal with `tenant_id = "00000000-0000-0000-0000-000000000000"`
- **When** the middleware runs
- **Then** `GetAsync(userId, null, …)` is called — not `GetAsync(userId, Guid.Empty, …)`

#### Scenario: Resolver default for roles

- **Given** an `IUserPermissionResolver` implementation that overrides only `GetAsync`
- **When** the middleware runs
- **Then** the interface's default `GetRolesAsync` returns an empty set and that empty set is stored under `RolesItemsKey`

#### Scenario: Resolver returns null

- **Given** an authenticated, identifiable caller and a resolver whose `GetAsync` returns null
- **When** the middleware runs
- **Then** `InvalidOperationException` is thrown naming `{ResolverType}.GetAsync`, and the next delegate is not invoked

#### Scenario: Host resolver's wildcard switched off

- **Given** `BirkoSecurityOptions.WildcardPermissionEnabled = false` registered and a resolver (not an `IAppliesWildcardOption`) answering `{ "*", "a" }`
- **When** the middleware runs for an authenticated, identifiable caller
- **Then** `{ "a" }` is stored under `ItemsKey`

#### Scenario: A resolver that applies the option itself is stored as it is

- **Given** `WildcardPermissionEnabled = false` and a resolver implementing `IAppliesWildcardOption` answering `{ "*" }`
- **When** the middleware runs for an authenticated, identifiable caller
- **Then** `{ "*" }` is stored under `ItemsKey`

#### Scenario: The loopback bypass principal is not resolved

- **Given** `UseResolvedPermissions` with the loopback bypass active, a resolver that answers an empty set for every id, and `WildcardPermissionEnabled` either true or false
- **When** a request without a token reaches an endpoint guarded by `.RequirePermission(...)`
- **Then** the resolver is never asked about `Guid.Empty`, `{ "*" }` is stored under `ItemsKey`, and the endpoint answers 200 — before TASK-824 the resolver's answer for `Guid.Empty` was stored and the request was answered 403

### Requirement: Endpoint permission filtering distinguishes 401 from 403

The system SHALL make `PermissionEndpointFilter` return a JSON `401` `{ error = "Unauthorized" }` when
`ICurrentUser` is not resolvable from request services or `IsAuthenticated` is false, and a JSON `403`
`{ error = "Forbidden", required = <permission> }` when the caller is authenticated but the permission set
contains neither the required permission nor the wildcard `"*"`. Otherwise it SHALL invoke the next filter.
The filter does not read `BirkoSecurityOptions.WildcardPermissionEnabled` itself: when it is false, a `"*"` from the
host's own permission data has already been left out where it entered (`ClaimsCurrentUser`, or
`PermissionResolutionMiddleware` for `ResolvedPermissionsCurrentUser`), so such a wildcard passes nothing; a `"*"`
Birko grants itself (the loopback bypass principal's, a grants admin's) is kept and passes. An `ICurrentUser` the application registers itself decides for itself.

#### Scenario: Superadmin passes any check

- **Given** an authenticated caller whose `Permissions` contains `"*"`
- **When** an endpoint guarded by `.RequirePermission("iot:device:write")` is invoked
- **Then** the handler runs

#### Scenario: Superadmin with the wildcard switched off

- **Given** `AddBirkoSecurity` with `WildcardPermissionEnabled = false` and an authenticated caller whose permission claim is `"*"`
- **When** an endpoint guarded by `.RequirePermission("iot:device:write")` is invoked
- **Then** a 403 is returned

#### Scenario: Authenticated but unauthorised

- **Given** an authenticated caller with `Permissions = { "iot:device:read" }`
- **When** the endpoint guarded by `"iot:device:write"` is invoked
- **Then** a 403 response is returned whose body names `required = "iot:device:write"`

#### Scenario: ICurrentUser not registered

- **Given** an application that never called `AddBirkoSecurity`
- **When** a `RequirePermission`-guarded endpoint is invoked
- **Then** `GetService(typeof(ICurrentUser))` yields null and a 401 is returned

#### Scenario: Null required permission

- **Given** a caller constructing the filter directly
- **When** `new PermissionEndpointFilter(null!)` is evaluated
- **Then** `ArgumentNullException` is thrown at construction

### Requirement: The claims permission checker only answers for the current caller

The system SHALL make `ClaimsPermissionChecker.HasPermissionAsync(userId, permission)` return `false`, and
`GetPermissionsAsync(userId)` return an empty list, whenever `ICurrentUser.IsAuthenticated` is false or `userId`
differs from `ICurrentUser.UserGuid` (including when the latter is null). For the matching, authenticated user it SHALL
return true when the permission set contains the permission or `"*"`. No store or database is consulted.

#### Scenario: Asking about somebody else

- **Given** a request authenticated as user A with `"*"` in its permissions
- **When** `HasPermissionAsync(userB, "users:read")` is called
- **Then** `false` is returned

#### Scenario: Unauthenticated caller

- **Given** a request with no principal, so `ICurrentUser.UserGuid` is null
- **When** `GetPermissionsAsync(someGuid)` is called
- **Then** an empty list is returned

#### Scenario: Claims on an unauthenticated identity

- **Given** a principal whose identity is not authenticated but carries user id A and a `"*"` permission claim
- **When** `HasPermissionAsync(A, "users:read")` is called
- **Then** `false` is returned

### Requirement: JWT bearer wiring accepts a token from the query string only where a header cannot be set

The system SHALL, in `AddBirkoJwtBearer`, throw `ArgumentNullException` for a null configure delegate, require a
non-empty `Secret` (`ArgumentException("JWT Secret is required.")` otherwise) of at least `MinSecretLength` (32)
characters (`ArgumentException` stating the minimum and the actual length otherwise), register
`JwtAuthenticationOptions`, `ClaimMappingOptions`, an `ITokenProvider` (`JwtTokenProvider`, built when first resolved
and given the container's `IDateTimeProvider` when one is registered) and `TokenServiceAdapter` as singletons, and
configure JWT bearer as both the default authenticate and challenge scheme. The bearer handler SHALL always validate
issuer, audience, signing key and lifetime, and accept only `HS256` (`ValidAlgorithms`) — with `ValidIssuer = Issuer`
(default `"Birko"`), `ValidAudience = Audience ?? Issuer`, and `ClockSkew = ClockSkewSeconds` seconds (default 60). In `OnMessageReceived` it SHALL take the token from a
non-empty `?token=` query-string parameter only when the request carries no `Authorization` header **and**
is a WebSocket upgrade, or has an `Accept` value containing `text/event-stream` (case-insensitive), or has a
path that starts, by segment and case-insensitively, with one of `JwtAuthenticationOptions.QueryTokenPathPrefixes`
(empty by default; each entry trimmed of whitespace and `/`, blank entries ignored). On any other request the
query parameter is ignored.

#### Scenario: Missing secret

- **Given** a configure delegate that leaves `Secret` empty
- **When** `AddBirkoJwtBearer` is called
- **Then** `ArgumentException("JWT Secret is required.")` is thrown at startup

#### Scenario: Short secret

- **Given** a configure delegate setting a 16-character `Secret`
- **When** `AddBirkoJwtBearer` is called
- **Then** `ArgumentException` is thrown at startup stating the secret must be at least 32 characters (it is 16)

#### Scenario: Registered clock stamps the token

- **Given** a registered `IDateTimeProvider` returning a fixed instant
- **When** the `ITokenProvider` resolved from the container generates a token
- **Then** its `iat` and `exp` derive from that instant, not from the system clock

#### Scenario: Audience defaults to issuer

- **Given** options with `Issuer = "MyApp"` and `Audience` left null
- **When** the bearer options are built
- **Then** `ValidAudience` is `"MyApp"`

#### Scenario: SSE connection carrying the token in the URL

- **Given** an `EventSource` request to `/events?token=<jwt>` with `Accept: text/event-stream` and no `Authorization` header
- **When** the request is authenticated
- **Then** `context.Token` is set from the query value and the request authenticates

#### Scenario: Ordinary request carrying a token in the URL

- **Given** a plain `GET /api/orders?token=<jwt>` with no `Authorization` header, not a WebSocket upgrade, and no configured prefix covering `/api`
- **When** the request is authenticated
- **Then** the query value is not used and the request is unauthenticated

#### Scenario: A header always wins over the query string

- **Given** a WebSocket upgrade carrying both `Authorization: Bearer <a>` and `?token=<b>`
- **When** the request is authenticated
- **Then** the query value is ignored and the header's token is the one validated

#### Scenario: A configured download path

- **Given** `QueryTokenPathPrefixes = ["/files/"]`
- **When** `GET /Files/report.pdf?token=<jwt>` arrives with no `Authorization` header
- **Then** the token is taken from the query string; `/filesystem?token=…` is not covered, because matching is by segment

### Requirement: One-line security registration selects a tenant resolver and defaults to strict tenancy

The system SHALL, in `AddBirkoSecurity`, throw `ArgumentNullException` for a null configure delegate, call
`AddBirkoJwtBearer` with the nested `Jwt` options (including
`QueryTokenPathPrefixes`), add `IHttpContextAccessor`, register the resolved `BirkoSecurityOptions` as a
singleton, register `ICurrentUser` → `ClaimsCurrentUser` as scoped **only when no `ICurrentUser` is already
registered** (`TryAddScoped`) and `IPermissionChecker` → `ClaimsPermissionChecker` as scoped,
register `Birko.Data.Tenant.Models.ITenantContext` as `Tenant.Current` plus `ITenantContext` →
`TenantContextAdapter`, and select the tenant resolver from `TenantResolverType`: `Header` →
`HeaderTenantResolver`, `Subdomain` → `SubdomainTenantResolver` (throwing `ArgumentException` when
`SubdomainLookup` is null), `Custom` → nothing registered. `RequireTenantHeaderMatchesClaim` SHALL default
to `true` and `WildcardPermissionEnabled` to `true`; the registered options instance is what `ClaimsCurrentUser`
receives and what `PermissionResolutionMiddleware` reads from request services, so `WildcardPermissionEnabled = false`
removes a host-supplied `"*"` from every caller's `Permissions` (a `"*"` Birko grants itself is kept, TASK-823).

The system SHALL also register an `IStartupFilter` that, after the application's pipeline has been built,
throws `InvalidOperationException` — so the host refuses to start — when `RequireTenantHeaderMatchesClaim` is
true and `UseBirkoTenantHeaderGuard()` was never called on the application builder (it marks the builder's
`Properties`). The guard is not inserted on the application's behalf, because it must run after
authentication; setting `RequireTenantHeaderMatchesClaim = false` is the explicit opt-out and starts as before.

#### Scenario: Subdomain resolution without a lookup

- **Given** options with `TenantResolver = Subdomain` and `SubdomainLookup = null`
- **When** `AddBirkoSecurity` is called
- **Then** `ArgumentException("SubdomainLookup is required when TenantResolver = Subdomain.")` is thrown

#### Scenario: Custom resolver

- **Given** options with `TenantResolver = Custom`
- **When** `AddBirkoSecurity` is called
- **Then** no `ITenantResolver` is registered and the application must register one itself

#### Scenario: Header/claim agreement is on by default

- **Given** a caller that supplies no explicit value
- **When** `BirkoSecurityOptions` is resolved from the container
- **Then** `RequireTenantHeaderMatchesClaim` is `true`

#### Scenario: Pipeline without the tenant header guard

- **Given** `AddBirkoSecurity` with default options and an application that never calls `app.UseBirkoTenantHeaderGuard()`
- **When** the host builds its pipeline
- **Then** `InvalidOperationException` is thrown naming `RequireTenantHeaderMatchesClaim` and `UseBirkoTenantHeaderGuard()`, and the host does not start

#### Scenario: Guard explicitly opted out

- **Given** `RequireTenantHeaderMatchesClaim = false` and no `UseBirkoTenantHeaderGuard()` call
- **When** the host builds its pipeline
- **Then** it starts

### Requirement: Switching to resolved permissions replaces the registered ICurrentUser

The system SHALL make `UseResolvedPermissions` remove every existing `ICurrentUser` service descriptor
and register `ICurrentUser` → `ResolvedPermissionsCurrentUser` as scoped, leaving the concrete
`IUserPermissionResolver` registration to the application. `UseBirkoPermissionResolution` SHALL add
`PermissionResolutionMiddleware` to the pipeline, which must be placed after `UseAuthentication`.

#### Scenario: Replacing the claim-based reader

- **Given** a service collection where `AddBirkoSecurity` already registered `ICurrentUser` → `ClaimsCurrentUser`
- **When** `UseResolvedPermissions()` is called
- **Then** resolving `ICurrentUser` yields a `ResolvedPermissionsCurrentUser`

#### Scenario: Called before AddBirkoSecurity

- **Given** a service collection on which `UseResolvedPermissions()` is called first and `AddBirkoSecurity` afterwards
- **When** `ICurrentUser` is resolved
- **Then** it is a `ResolvedPermissionsCurrentUser` and it is the only `ICurrentUser` registration — `AddBirkoSecurity`'s `TryAddScoped` added nothing, so the order of the two calls does not matter

#### Scenario: Resolver not registered

- **Given** `UseResolvedPermissions` and `UseBirkoPermissionResolution` are both wired but no `IUserPermissionResolver` is registered
- **When** a request reaches the middleware
- **Then** the middleware's `IUserPermissionResolver` parameter cannot be resolved and the request fails with the container's own resolution exception

### Requirement: An opt-in loopback bypass applies only while every bound address is loopback

When `BirkoSecurityOptions.LoopbackBypass` is true and `UseBirkoLoopbackBypass()` runs between authentication and
authorization, the system SHALL run an unauthenticated request as a principal holding the `*` permission only if every
address in the server's `IServerAddressesFeature` is loopback. Unknown, wildcard or non-loopback addresses SHALL enforce
authentication, and an authenticated request SHALL keep its own principal. An enabled bypass without the middleware
SHALL refuse to start (TASK-522), and an enabled bypass SHALL also refuse to start when `AddBirkoForwardedHeaders`
trusts any proxy, whichever of the two registrations came first, because a proxy on the same machine forwards remote
callers over loopback (TASK-829); an empty proxy list starts. A proxy not registered there is not seen. The bypass principal (authentication type `LoopbackBypass.AuthenticationType`, user
id `Guid.Empty`) is Birko's own, so with `WildcardPermissionEnabled = false` `ClaimsCurrentUser` keeps its `*`
(TASK-823); under `ResolvedPermissionsCurrentUser`, `PermissionResolutionMiddleware` stores the bypass principal's own
permission claims (its `*`) instead of asking the resolver, so a bypassed request passes there too (TASK-824).

#### Scenario: Configured loopback URL but bound to all interfaces

- **Given** `LoopbackBypass = true`, `--urls http://127.0.0.1:0` and a Kestrel `ListenAnyIP`
- **When** a request without a token arrives
- **Then** it is answered 401, because the bound addresses include `[::]` (deciding from the configured URL bypassed here)

#### Scenario: Off never bypasses

- **Given** `LoopbackBypass = false` and a server bound to loopback only
- **When** a request without a token arrives
- **Then** authentication is enforced

#### Scenario: An authenticated request keeps its principal

- **Given** the bypass is active and a request carries a valid token
- **When** it is authorized
- **Then** it runs as the token's principal, not as the `*` principal

#### Scenario: The bypass keeps its wildcard with the option off

- **Given** the bypass is active, `WildcardPermissionEnabled = false` and `ICurrentUser` → `ClaimsCurrentUser`
- **When** a request without a token reads `ICurrentUser.Permissions`
- **Then** the set contains `"*"`

#### Scenario: Bypass behind a trusted proxy (TASK-829)

- **Given** `LoopbackBypass = true`, `UseBirkoLoopbackBypass()` in the pipeline, and `AddBirkoForwardedHeaders` trusting `127.0.0.1`, registered before or after `AddBirkoSecurity`
- **When** the host starts
- **Then** it throws `InvalidOperationException` naming the trusted proxies; with an empty proxy list it starts

### Requirement: Forwarded headers are believed only from the host's one registered list, ahead of the whole pipeline

`AddBirkoForwardedHeaders(configure)` (or `(section)`, bound from `Birko:ForwardedHeaders`) SHALL register one list of
trusted proxies (`BirkoForwardedHeadersOptions.TrustedProxies`, parsed strictly by `TrustedProxyList.Parse`), register
a copy of it as `TrustedProxySettings` for the other readers, and configure ASP.NET's `ForwardedHeadersOptions` in a
`PostConfigure`, after every `Configure` whatever the registration order: `KnownProxies`, `KnownIPNetworks` and
`AllowedHosts` are cleared and refilled from this list only, `ForwardLimit` (default 1) applied, and
`X-Forwarded-For` read, plus `X-Forwarded-Proto` while `ForwardProto` (default true). With an empty list the system
SHALL set `ForwardedHeaders = None`, so nobody is trusted even through a manual `UseForwardedHeaders()` or
`ASPNETCORE_FORWARDEDHEADERS_ENABLED` (ASP.NET reads two empty lists as trust-every-sender, and trusts loopback by
default). There SHALL be no `Use…` call: a startup filter inserted first in the service collection puts
`UseForwardedHeaders()` at the front of the pipeline when the list is non-empty, followed by a step that removes
`X-Forwarded-For`, `-Proto`, `-Host` and `-Prefix` from every request (what ASP.NET consumed stays in `X-Original-*`), so
a second forwarded-headers pass has nothing left to read, and sets `HttpContext.Items[TrustedProxySettings.ResolvedItemKey]`
whether or not the peer was trusted (TASK-829).

#### Scenario: Proxy chain through a trusted proxy

- **Given** trusted proxies `["127.0.0.1"]` and a request from `127.0.0.1` with `X-Forwarded-For: 198.51.100.1, 203.0.113.7` and `X-Forwarded-Proto: https`
- **When** the app reads the connection
- **Then** `RemoteIpAddress` is `203.0.113.7` and the scheme is `https`

#### Scenario: Untrusted peer

- **Given** trusted proxies `["10.0.0.5"]` and a request from `127.0.0.1` with `X-Forwarded-For: 1.2.3.4`
- **When** the app reads the connection
- **Then** `RemoteIpAddress` stays `127.0.0.1`

#### Scenario: Nothing configured, headers switched on elsewhere

- **Given** `AddBirkoForwardedHeaders(_ => { })`, a `Configure<ForwardedHeadersOptions>` switching on `XForwardedFor | XForwardedProto` (registered before or after), and an app calling `UseForwardedHeaders()`
- **When** a loopback request sends `X-Forwarded-For: 1.2.3.4` and `X-Forwarded-Proto: https`
- **Then** `RemoteIpAddress` stays `127.0.0.1` and the scheme `http`; without the registration the same setup answers `1.2.3.4`

#### Scenario: A second pass cannot read a hop the client wrote

- **Given** trusted proxies `["127.0.0.0/8"]`, `ForwardLimit = 1`, the app's own `UseForwardedHeaders()`, and `X-Forwarded-For: 1.2.3.4, 127.0.0.9`
- **When** the request runs
- **Then** `RemoteIpAddress` is `127.0.0.9`: the first pass stopped at the limit and removed the header, so `1.2.3.4` is never believed

#### Scenario: Applied before the app's first middleware

- **Given** a trusted proxy `127.0.0.1` and an app whose first `Use` reads `RemoteIpAddress`
- **When** a request with `X-Forwarded-For: 203.0.113.7` arrives
- **Then** that first middleware already sees `203.0.113.7`

### Requirement: The forwarded-headers registration refuses at startup a list it cannot honour

`AddBirkoForwardedHeaders` SHALL throw `InvalidOperationException` at registration, its message prefixed
`Birko:ForwardedHeaders:` and naming the offending setting, when a `TrustedProxies` entry is refused by the strict parse
(see the trusted-proxy list requirement: malformed, blank, an unset `${VAR}`, a short or bracketed address, an address
with a port, a `/0` network such as `0.0.0.0/0`), when `ForwardLimit` is below 1, when `AllowedHosts` has a blank entry,
when `AllowedHosts` is non-empty while `TrustedProxies` is empty, and when it is called a second time on the same
service collection (TASK-829).

#### Scenario: Malformed entry

- **Given** `TrustedProxies = ["10.0.0.300"]` (or `"10.0.0.0/40"`, `"unknown"`)
- **When** `AddBirkoForwardedHeaders` runs
- **Then** `InvalidOperationException` is thrown naming the entry

#### Scenario: Limit below one

- **Given** a trusted proxy and `ForwardLimit = 0`
- **When** `AddBirkoForwardedHeaders` runs
- **Then** `InvalidOperationException` is thrown naming `ForwardLimit`

#### Scenario: Allowed hosts without a proxy

- **Given** `AllowedHosts = ["app.example.com"]` and no trusted proxies
- **When** `AddBirkoForwardedHeaders` runs
- **Then** `InvalidOperationException` is thrown, because no `X-Forwarded-Host` could ever be believed

#### Scenario: Registered twice

- **Given** a service collection that already called `AddBirkoForwardedHeaders`
- **When** it is called again
- **Then** `InvalidOperationException` is thrown: a host has one list of trusted proxies

### Requirement: A forwarded host is believed only when listed in AllowedHosts

The system SHALL read `X-Forwarded-Host` only when `BirkoForwardedHeadersOptions.AllowedHosts` is non-empty, and SHALL
then accept only a value matching one of those entries (trimmed; ASP.NET's `*.example.com` wildcard form allowed); with
no allowed hosts, or for an unlisted value, `Request.Host` stays the `Host` the proxy sent (TASK-829).

#### Scenario: Host forwarding off by default

- **Given** a trusted proxy and no `AllowedHosts`
- **When** a request sends `X-Forwarded-Host: app.example.com`
- **Then** `Request.Host` is the proxy's own host

#### Scenario: Listed and unlisted hosts

- **Given** a trusted proxy and `AllowedHosts = ["app.example.com"]`
- **When** requests send `X-Forwarded-Host: app.example.com` and `X-Forwarded-Host: evil.example.com`
- **Then** the first sets `Request.Host` to `app.example.com`, the second leaves the proxy's host

### Requirement: Static-token authentication allows everything only when deliberately switched off

The system SHALL treat `AuthenticationConfiguration.Enabled = false` as the **only** state in which every
caller is allowed through, exposed as `AuthenticationService.IsAuthenticationDisabled`. When `Enabled` is
true but no expanded token or binding survived initialisation, the service SHALL **reject** every caller
rather than allowing them, SHALL report the state through `IsMisconfigured`, and SHALL log an error at
construction naming both the likely causes and the deliberate opt-out.

`IsAuthenticationEnabled` SHALL continue to return true only when `Enabled` is true **and** at least one
expanded token or binding survived initialisation — it answers "enabled and configured", which is a
different question from the one a gate asks, and it is unchanged because five transport wrappers expose it.

#### Scenario: Feature switched off

- **Given** a configuration with `Enabled = false` and several tokens
- **When** `ValidateToken(null, "10.0.0.1")` is called
- **Then** it returns `true`, and `IsMisconfigured` is false — a deliberate switch-off is not a fault

#### Scenario: Enabled but nothing configured

- **Given** a configuration with `Enabled = true`, `Tokens` empty and `TokenBindings` empty
- **When** `ValidateToken("anything", "10.0.0.1")` is called
- **Then** it returns `false`, and so does `ValidateToken(null, "10.0.0.1")`
- **And** `IsMisconfigured` is true while `IsAuthenticationEnabled()` remains false

#### Scenario: Enabled with tokens that do not survive expansion

- **Given** a configuration with `Enabled = true` and `Tokens` containing only whitespace, or a `${VAR}`
  whose environment variable exists and is **blank** (so `GetEnvironmentVariable` returns `""`, the
  `?? value` fallback does not fire, and the token is dropped)
- **When** `ValidateToken` is called with any input
- **Then** it returns `false`

#### Scenario: Enabled with a `${VAR}` that names an absent variable

- **Given** a configuration with `Enabled = true` and a single token `"${MISSING}"` whose variable is unset
- **When** `ValidateToken` is called
- **Then** the literal `"${MISSING}"` is retained as the token, so `IsMisconfigured` is false and the
  service fails **closed** — every real token is rejected and only the literal is accepted

#### Scenario: Enabled and configured, no token presented

- **Given** a configuration with `Enabled = true` and one token
- **When** `ValidateToken("   ", "10.0.0.1")` is called
- **Then** it returns `false` and a warning naming the client IP is logged

### Requirement: Token bindings are evaluated before plain tokens and short-circuit the decision

The system SHALL evaluate `TokenBindings` first, in configuration order, comparing each binding's token with the
presented one by `CryptographicOperations.FixedTimeEquals` over their UTF-8 bytes (exact, ordinal equality, whose
time does not depend on how much of the content matched; lengths may still differ observably). On the **first**
binding whose token matches, the outcome SHALL be decided there:
`false` when the client IP is null or whitespace, `true` when the binding's `AllowedIps` contains the client's
address, and `false` otherwise — the plain `Tokens` list is not consulted afterwards. The comparison SHALL be of
parsed IP addresses, never of text (TASK-831): each `AllowedIps` entry is parsed at construction and the client IP
at each call (an `IP:port` or `[IPv6]:port` client is reduced to its address), both with an IPv4-mapped IPv6
address reduced to IPv4, so one address matches however either side writes it, and a client IP that is not an
address matches nothing. An `AllowedIps` entry that is not an IP address SHALL be skipped and logged at error level
at construction; it never matches a client spelled the same way. Only when no binding
token matched SHALL the expanded `Tokens` be checked for an exact match, comparing the presented token with
**every** configured token in fixed time, without stopping at a match. A configuration that is
enabled but yields neither collection after expansion SHALL return `false` and log
"Authentication enabled but no tokens or bindings configured".

#### Scenario: IP-bound token from the wrong address

- **Given** a binding `{ Token = "T", AllowedIps = ["10.0.0.1"] }` and also `Tokens = ["T"]`
- **When** `ValidateToken("T", "10.0.0.2")` is called
- **Then** it returns `false` — the matching binding decides, and the plain-token list is never reached

#### Scenario: IP unknown for an IP-bound token

- **Given** the same binding
- **When** `ValidateToken("T", null)` is called
- **Then** it returns `false`

#### Scenario: Binding with an empty allow-list

- **Given** a binding `{ Token = "T", AllowedIps = [] }` with `Enabled = true`
- **When** `ValidateToken("T", "10.0.0.1")` is called
- **Then** it returns `false` for every possible IP, while the binding still makes `IsAuthenticationEnabled()` true
- **And** an error was logged at construction saying the binding has no allowed IP after expansion, so its token is refused from every address — the binding is kept, so a plain `Tokens` entry for the same token is still not reached

#### Scenario: IPv4-mapped client against an IPv4 entry

- **Given** a binding `{ Token = "T", AllowedIps = ["203.0.113.7"] }` — or the entry written `"::ffff:203.0.113.7"` and the client plain
- **When** `ValidateToken("T", "::ffff:203.0.113.7")` is called, the form a dual-stack socket (Kestrel bound to `[::]`) reports for an IPv4 client, including through the WebSocket token binding with or without `AddBirkoForwardedHeaders`
- **Then** it returns `true`, while `"::ffff:203.0.113.8"` is refused

#### Scenario: Two spellings of one IPv6 address

- **Given** a binding `{ Token = "T", AllowedIps = ["2001:db8::1"] }`
- **When** `ValidateToken("T", "2001:DB8:0:0::0001")` is called
- **Then** it returns `true`, and `ValidateToken("T", "2001:db8::2")` returns `false`

#### Scenario: An entry that is not an address is skipped

- **Given** a binding `{ Token = "T", AllowedIps = ["unknown", "203.0.113.7"] }`
- **When** `ValidateToken("T", "unknown")` and `ValidateToken("T", "203.0.113.7")` are called
- **Then** the first returns `false` and the second `true` — `"unknown"` was logged at error level at construction and dropped, where it used to be kept as text and match a client spelled the same way; a binding whose every entry is dropped is the empty allow-list above

#### Scenario: Plain token accepted

- **Given** `Tokens = ["T"]` with no bindings and `Enabled = true`
- **When** `ValidateToken("T", "10.0.0.9")` is called
- **Then** it returns `true`

### Requirement: Configured tokens and IPs may be `${ENV_VAR}` references, resolved once at construction

The system SHALL expand any value of the exact form `${NAME}` via
`Environment.GetEnvironmentVariable(NAME)`, falling back to the literal `${NAME}` text when the variable is
unset, and SHALL treat a malformed reference with an empty or whitespace name (e.g. `"${}"`) as a literal
without querying the environment. Values that are not wrapped in `${…}` SHALL pass through unchanged.
Expansion SHALL happen once, in the constructor, under a write lock, discarding any token or IP that expands
to null/whitespace; `ValidateToken` reads the snapshot under a read lock. There is no reload API — a later
environment or configuration change has no effect on an existing instance.

#### Scenario: Token supplied by the environment

- **Given** `Tokens = ["${API_TOKEN}"]` and `API_TOKEN=s3cret` set before construction
- **When** `ValidateToken("s3cret", ip)` is called
- **Then** it returns `true`

#### Scenario: Unset variable stays literal

- **Given** `Tokens = ["${MISSING}"]` with `MISSING` unset
- **When** `ValidateToken("${MISSING}", ip)` is called
- **Then** it returns `true`, because the unexpanded literal was cached as the valid token

#### Scenario: Malformed reference

- **Given** the value `"${}"`
- **When** `ExpandEnvironmentVariable("${}")` is called
- **Then** `"${}"` is returned and no environment lookup occurs

#### Scenario: Late environment change is not observed

- **Given** a service constructed while `API_TOKEN` was unset
- **When** `API_TOKEN` is set afterwards and `ValidateToken("s3cret", ip)` is called
- **Then** it returns `false`

### Requirement: The service releases its lock and believes forwarding headers only from trusted proxies

The system SHALL implement `IDisposable` on `AuthenticationService`, disposing the
`ReaderWriterLockSlim` once and idempotently — the disposed flag is claimed with `Interlocked.Exchange`, so two
concurrent `Dispose` calls dispose it once.

`GetClientIpAddress(getHeaderValue, fallbackIp, trustedProxies, mode)` SHALL return the connection's own address
(`fallbackIp`, unchanged) whenever `trustedProxies` is null or empty, or `fallbackIp` is not one of them —
the forwarding headers are then not read at all. Only when the peer is trusted SHALL it consult, in order:
`X-Forwarded-For`, walked from the **right**, returning the first hop that is not itself a trusted proxy (or
the leftmost hop when every hop is trusted); then `X-Real-IP`; then `CF-Connecting-IP`; and finally `fallbackIp`.
Only an address is an answer (TASK-651): a returned value is the parsed address, without a port and with an
IPv4-mapped address unwrapped; a hop that is not an address ends the walk with `fallbackIp`, and a single-address
header that is not one is skipped (an `X-Forwarded-For: 1.2.3.4, unknown` returned `"unknown"`). The trusted-proxy
entries are read by `TrustedProxyList.Parse(entries, mode)` (TASK-829) in the optional `mode`, `TrustedProxyParsing.Lenient`
by default because the list is parsed on every call (TASK-830; `Strict` throws `FormatException` naming a bad entry), and
matched with `TrustedProxyList.Contains`: an address,
compared after mapping IPv4-mapped IPv6 to IPv4, or a CIDR range (it contains `/`), matched against the address and its
IPv4-mapped form; an address given with a port (`10.0.0.5:51234`, `[::1]:51234`) is parsed to its address; an
unparseable address is never trusted, and an entry the lenient parse skips trusts nothing. The instance method
`ResolveClientIp(getHeaderValue, connectionIp)` SHALL apply the configuration's
`AuthenticationConfiguration.TrustedProxies` (empty by default), parsed once at construction, before the lock is
allocated, by `AuthenticationService.ParseTrustedProxies(config, logger)` in the configuration's
`AuthenticationConfiguration.TrustedProxyParsing` mode (TASK-830). `Strict`, the default, SHALL refuse a bad entry with
`InvalidOperationException` whose message begins `<configuration type name>.TrustedProxies: `, quotes the entry and
suggests `TrustedProxyParsing = Lenient`, wrapping the parser's `FormatException`; `Lenient` SHALL skip it and log an
error naming it and the reason (the behaviour before TASK-830). The REST, SOAP and SSE
authentication wrappers resolve the client IP through `ResolveClientIp`; the WebSocket one does too, except behind
`AddBirkoForwardedHeaders` (see the WebSocket forwarded-headers requirement).

#### Scenario: Proxy chain behind a trusted proxy

- **Given** `X-Forwarded-For: 203.0.113.7, 10.0.0.1`, a fallback of `10.0.0.1` and trusted proxies `["10.0.0.0/8"]`
- **When** `GetClientIpAddress` is called
- **Then** `"203.0.113.7"` is returned — `10.0.0.1` is skipped as a trusted hop

#### Scenario: Forged header from an untrusted peer

- **Given** a direct connection from `198.51.100.9` sending `X-Forwarded-For: 10.0.0.1`, and no trusted proxies configured
- **When** `ResolveClientIp` is called
- **Then** `"198.51.100.9"` is returned, so the forged address cannot satisfy a token binding's allow-list

#### Scenario: Client-written left end is not believed

- **Given** trusted proxies `["10.0.0.5"]`, a fallback of `10.0.0.5` and `X-Forwarded-For: 10.0.0.1, 203.0.113.7`
- **When** `GetClientIpAddress` is called
- **Then** `"203.0.113.7"` is returned — the rightmost hop no trusted proxy vouches for, not the `10.0.0.1` the client prepended

#### Scenario: No forwarding headers

- **Given** a trusted peer `"127.0.0.1"`, all three headers absent and a fallback of `"127.0.0.1"`
- **When** `GetClientIpAddress` is called
- **Then** `"127.0.0.1"` is returned

#### Scenario: Double dispose

- **Given** a disposed `AuthenticationService`
- **When** `Dispose()` is called again
- **Then** it returns without touching the already-disposed lock

#### Scenario: A garbage entry trusts nothing (TASK-829)

- **Given** `X-Forwarded-For: 198.51.100.1, 203.0.113.7, 10.0.0.9`, a fallback of `10.0.0.5` and trusted proxies `["garbage"]`
- **When** `GetClientIpAddress` is called
- **Then** `"10.0.0.5"` is returned

#### Scenario: A bad entry refuses at construction (TASK-830)

- **Given** a transport configuration `TransportConfig` with the default parsing and `TrustedProxies = ["10.0.0.5", entry]`, entry `10.0.0.300`, `10.0.0.0/40`, `0.0.0.0/0`, `10.5` or an unset `${VAR}`
- **When** an `AuthenticationService` is constructed over it
- **Then** `InvalidOperationException` is thrown, `TransportConfig.TrustedProxies: ` naming the entry (or saying the variable is not set) and suggesting `TrustedProxyParsing = Lenient`, with the `FormatException` inside

#### Scenario: Lenient opts back in to skipping (TASK-830)

- **Given** `TrustedProxyParsing = Lenient` and `TrustedProxies = ["10.0.0.300", "10.0.0.5"]`
- **When** the service is constructed and `ResolveClientIp` reads `X-Forwarded-For: 203.0.113.7` from peer `10.0.0.5`
- **Then** construction succeeds and `"203.0.113.7"` is returned; the bad entry is skipped and logged

#### Scenario: The static walk is lenient unless asked (TASK-830)

- **Given** `X-Forwarded-For: 203.0.113.7` from a fallback of `10.0.0.5`
- **When** `GetClientIpAddress` is called with `["garbage", "10.0.0.5"]` and no mode, and with `["garbage"]` and `TrustedProxyParsing.Strict`
- **Then** the first returns `"203.0.113.7"`; the second throws `FormatException` quoting `'garbage'`

### Requirement: A trusted-proxy list has one parser, strict unless a transport opts into lenient

`TrustedProxyList` SHALL be the one parser of every trusted-proxy list (`AuthenticationConfiguration.TrustedProxies`
and `TrustedProxySettings.TrustedProxies`, TASK-829). Each entry is `${VAR}`-expanded and trimmed; an entry with a `/`
is a CIDR network, and a network of one address (`/32`, `/128`) is the same entry as the bare address; otherwise it is
an address, IPv4-mapped addresses reduced to IPv4. A null or empty list is `Empty`, which trusts nobody. `Contains`
SHALL match an address, or an address inside a network, in its own and its IPv4-mapped form, and SHALL answer false for
null. `SameAs` SHALL compare the trusted addresses and networks as a set, in any order.

`Parse` (strict) SHALL throw `FormatException` naming the first entry that is blank, names a `${VAR}` that is not set,
is not a CIDR network, has prefix length 0 (`0.0.0.0/0`, `::/0`: "trusts every sender"), or is not an address written
in full: IPv4 as four dotted decimal parts (`10.5` refused), IPv6 without brackets (`[::1]`, `[::1]:80` refused), and no
port (`10.0.0.5:8080` refused). `ParseLenient` SHALL instead skip such an entry and pass it with the reason to an
optional callback, and SHALL accept what the strict parse refuses only for its form: a `/0` network, a short IPv4 form,
a bracketed IPv6 address, and an address with a port (the port ignored). `Parse(entries, mode, onSkipped)` SHALL
dispatch on `TrustedProxyParsing` (TASK-830): `Strict` to `Parse`, `Lenient` to `ParseLenient`. The forwarded-headers
registration always parses strictly; a transport's `AuthenticationConfiguration` parses in its `TrustedProxyParsing`,
`Strict` by default (TASK-830).

#### Scenario: IPv4-mapped peers match

- **Given** `Parse(["10.0.0.5", "172.18.0.0/16", "::1"])`
- **When** `Contains` is asked about `::ffff:10.0.0.5`, `::ffff:172.18.44.2` and `::1`
- **Then** each is `true`; `10.0.0.6`, `172.19.0.1` and null are `false`

#### Scenario: Strict parse refuses and names the entry

- **Given** a list `["10.0.0.5", entry]` with entry `10.0.0.300`, `unknown`, `10.0.0.5:8080`, `10.0.0.0/40`, `10.5`, `[::1]:80`, `[::1]`, `0.0.0.0/0`, `::/0` or a blank
- **When** `Parse` is called
- **Then** `FormatException` is thrown whose message quotes the entry and its reason

#### Scenario: Unset variable

- **Given** an entry `${NAME}` with `NAME` unset
- **When** `Parse` is called
- **Then** `FormatException` is thrown saying the variable is not set; with `NAME=10.9.8.7` the list contains `10.9.8.7`

#### Scenario: Lenient parse skips and reports

- **Given** `ParseLenient(["10.0.0.300", "10.0.0.0/40", " ", "10.0.0.5:8080", "192.168.0.0/24"], callback)`
- **When** it parses
- **Then** the callback receives `10.0.0.300`, `10.0.0.0/40` and `" "`, and the list contains `10.0.0.5` and `192.168.0.9`

#### Scenario: Same list in another spelling

- **Given** `Parse(["10.0.0.5", "172.18.0.0/16"])`
- **When** `SameAs` compares it with `["172.18.0.0/16", "::ffff:10.0.0.5"]` and with `["10.0.0.5/32", "172.18.0.0/16"]`
- **Then** both are `true`; against `["10.0.0.5"]` or `Empty` it is `false`

### Requirement: An inbound OIDC id token is refused, never waved through, whenever it cannot be verified

The system SHALL make `OidcIdTokenVerifier.VerifyAsync` return a refusal with a distinct
`OidcVerificationOutcome` for every reason it cannot produce a verified identity, and SHALL never throw for
untrusted input: `ProviderNotConfigured` for a null/whitespace provider name, an unknown provider name, or a
provider whose `OidcProviderOptions.FirstMissingSetting()` reports a missing `ClientId`, `Issuer` or
`JwksUri`; `NoTokenSupplied` for a null/whitespace token; `SigningKeysUnavailable` when no key could be
obtained; `TokenInvalid` when validation failed or the validated token is not a `JsonWebToken`; and
`SubjectMissing` when the verified payload carries no non-whitespace `sub`. `Reason` SHALL be a log-safe
string that never contains token or key material, and `Identity` SHALL be non-null exactly when
`IsVerified` is true.

#### Scenario: A bare provider key is not proof

- **Given** a configured `"google"` provider and a caller that supplies the provider name but no id token
- **When** `VerifyAsync("google", null)` is called
- **Then** the outcome is `NoTokenSupplied` and `Identity` is null

#### Scenario: No providers configured at all

- **Given** a verifier constructed with an empty provider map
- **When** `VerifyAsync("google", someToken)` is called
- **Then** the outcome is `ProviderNotConfigured` with the reason "no OIDC providers are configured"

#### Scenario: Half-configured provider

- **Given** a `"google"` entry whose `JwksUri` is empty
- **When** `VerifyAsync("google", validToken)` is called
- **Then** the outcome is `ProviderNotConfigured` and the reason names `JwksUri`

#### Scenario: JWKS unreachable is not the same as a bad token

- **Given** a fully configured provider whose key source returns an empty collection
- **When** `VerifyAsync` is called with any token
- **Then** the outcome is `SigningKeysUnavailable`, not `TokenInvalid`

#### Scenario: Token without a subject

- **Given** a correctly signed, in-date token for the right audience that omits `sub`
- **When** `VerifyAsync` is called
- **Then** the outcome is `SubjectMissing`

### Requirement: OIDC id-token validation is asymmetric-only and audience-bound

The system SHALL validate an id token with `ValidateIssuer = true` against `OidcProviderOptions.Issuer`,
`ValidateAudience = true` against `ClientId` plus every non-whitespace entry of `AdditionalAudiences`,
`ValidateIssuerSigningKey = true` against the fetched keys, `RequireSignedTokens = true`,
`ValidateLifetime = true`, `RequireExpirationTime = true`, and a `ValidAlgorithms` allow-list restricted to
RS256/384/512, PS256/384/512 and ES256/384/512 — so `HS*` and `none` are rejected, closing the
algorithm-confusion path where a provider's public key is used as an HMAC secret. Clock skew SHALL default
to `DefaultClockSkew` (2 minutes) and be overridable.

#### Scenario: HS256-signed token using the provider's public key as the secret

- **Given** a token forged with `alg: HS256` and the provider's published RSA public key as the HMAC secret
- **When** `VerifyAsync` is called
- **Then** the outcome is `TokenInvalid` — `HS256` is not in `AllowedAlgorithms`

#### Scenario: Token minted for another relying party

- **Given** a genuine, correctly signed provider token whose `aud` is a different client id
- **When** `VerifyAsync` is called
- **Then** the outcome is `TokenInvalid`

#### Scenario: Sibling native-app audience explicitly widened

- **Given** `AdditionalAudiences = ["native-client-id"]`
- **When** a token with `aud: "native-client-id"` is verified
- **Then** it verifies successfully

#### Scenario: Token with no exp

- **Given** a signed token with the right issuer and audience but no `exp` claim
- **When** `VerifyAsync` is called
- **Then** the outcome is `TokenInvalid`, because `RequireExpirationTime` is true

### Requirement: A rotated provider key triggers exactly one forced key refresh

The system SHALL, when validation fails with `SecurityTokenSignatureKeyNotFoundException`, retry validation
exactly once with `forceRefresh = true` so a provider's key rotation does not lock users out until the cache
expires. The system SHALL report "keys were available" separately from "the token validated", so an
unavailable key set is never reported as an invalid token.

#### Scenario: Key rotated since the last fetch

- **Given** a cached key set that predates the provider's rotation and a token signed with the new key
- **When** `VerifyAsync` is called
- **Then** the first attempt fails with an unknown `kid`, a forced refresh fetches the new key set, and the token verifies

#### Scenario: Refresh also yields nothing

- **Given** a cached key set that does not contain the token's `kid` and a JWKS endpoint that is down
- **When** `VerifyAsync` is called
- **Then** the retry still has keys (the stale cached set) so the outcome is `TokenInvalid`

### Requirement: The verified identity is derived only from the verified payload

The system SHALL read `sub` from the validated `JsonWebToken` payload rather than from the mapped
`ClaimsIdentity`, so no inbound claim-type mapping can shadow it, and SHALL return it trimmed as
`VerifiedOidcIdentity.Subject`. The system SHALL set `Provider` to the canonical form
(`provider.Trim().ToLowerInvariant()`), lower-case and trim `email` (null when absent or whitespace), read
`email_verified` as either a JSON boolean or a parseable string and default it to `false`, and take
`DisplayName` from `name`, else `preferred_username`, else null.

#### Scenario: Provider name canonicalised

- **Given** `VerifyAsync("GOOGLE", token)` against a configured `"google"` provider
- **When** verification succeeds
- **Then** `Identity.Provider` is `"google"`

#### Scenario: email_verified sent as a string

- **Given** a token whose payload contains `"email_verified": "true"`
- **When** verification succeeds
- **Then** `Identity.EmailVerified` is true

#### Scenario: email_verified absent

- **Given** a token with an `email` claim but no `email_verified`
- **When** verification succeeds
- **Then** `Identity.EmailVerified` is false — the framework never asserts verification on the provider's behalf

#### Scenario: Mixed-case email

- **Given** a token with `"email": " User@Example.COM "`
- **When** verification succeeds
- **Then** `Identity.Email` is `"user@example.com"`

### Requirement: Provider names are matched by their canonical form and duplicates fail at construction

The system SHALL always re-key the supplied provider map by `Canonical(name)` (trim + lower-case invariant)
under an ordinal comparer, whatever comparer the caller's dictionary uses, so `"Google"`, `"google"` and
`" Google "` resolve identically. A map that holds two spellings of the same canonical name SHALL therefore
throw at construction rather than silently preferring one at login time. A null key source or null map SHALL
throw `ArgumentNullException`.

The lookup SHALL use the canonical form of the supplied name — the same form used for the key-source cache
key and the returned identity — so matching is both case- and surrounding-whitespace-insensitive.

#### Scenario: Case-insensitive lookup from an ordinal dictionary

- **Given** an ordinal dictionary containing only `"google"`
- **When** the verifier is constructed and `VerifyAsync("GOOGLE", token)` is called
- **Then** the `"google"` options are used

#### Scenario: Surrounding whitespace in the supplied name

- **Given** a configured `"google"` provider
- **When** `VerifyAsync("  google  ", validToken)` is called
- **Then** the `"google"` options are used, not `ProviderNotConfigured`

#### Scenario: Two spellings of one provider

- **Given** an ordinal dictionary containing both `"Google"` and `"google"` (or `"google"` and `" google"`)
- **When** `new OidcIdTokenVerifier(keySource, providers)` is constructed
- **Then** the re-keying `ToDictionary` throws for the duplicate key, at construction

### Requirement: JWKS key sets are cached per provider and JWKS URI and served stale on failure for a bounded time

The system SHALL make `HttpOidcSigningKeySource.GetSigningKeysAsync` return the cached key set while it is
younger than the cache duration (`DefaultCacheDuration` = 1 hour, overridable) unless `forceRefresh` is
requested. Entries SHALL be keyed by the provider name **and** `OidcProviderOptions.JwksUri`, so a provider pointed at
another endpoint is fetched afresh. At most one fetch per key SHALL run at a time: a caller that finds no fresh entry
waits on that key's gate, then re-checks — an ordinary call takes any entry fresh by then, a forced refresh takes only
an entry fetched at or after the moment it asked — and fetches only if neither applies. Waiting on the gate honours
the caller's `CancellationToken`. It SHALL fetch `OidcProviderOptions.JwksUri` and cache only a **non-empty** result — a JWKS that
parses but exposes no signing keys SHALL be returned without being cached, and SHALL set `LastFetchError`.
On any exception other than `OperationCanceledException` it SHALL record `LastFetchError` and return the
previously cached (stale) key set only while that set is younger than the maximum stale age
(`DefaultMaxStaleAge` = 24 hours, overridable), otherwise an empty collection; `OperationCanceledException`
SHALL propagate. `LastServedStale` SHALL be true exactly when the last answer was a stale set served because
a fetch failed. Ages SHALL be measured with the injectable `IDateTimeProvider` (the system clock by
default). Cache keys (provider and URI) SHALL be compared case-insensitively.

#### Scenario: Second call inside the window does not hit the network

- **Given** a successful fetch 5 minutes ago and a 1-hour cache duration
- **When** `GetSigningKeysAsync(provider, options, forceRefresh: false)` is called
- **Then** the cached keys are returned and no HTTP request is made

#### Scenario: Provider moved to another JWKS endpoint

- **Given** keys cached for provider `google` from URI A 5 minutes ago
- **When** keys are requested for `google` with options naming URI B
- **Then** URI B is fetched; the keys from A are not served

#### Scenario: Concurrent first logins

- **Given** an empty cache and 20 concurrent requests for the same provider and URI
- **When** they all call `GetSigningKeysAsync`
- **Then** one HTTP request is made and all 20 receive its keys

#### Scenario: Transient network failure

- **Given** a cached key set and a JWKS endpoint that now returns 503
- **When** the cache has expired and keys are requested
- **Then** `LastFetchError` is set to the thrown exception and the stale cached keys are returned
- **And** `LastServedStale` is true

#### Scenario: Endpoint down past the maximum stale age

- **Given** a key set cached 25 hours ago, the default 24-hour maximum stale age, and a JWKS endpoint that fails
- **When** keys are requested
- **Then** an empty collection is returned and `LastServedStale` is false, so a key the provider revoked while the endpoint was down stops being accepted

#### Scenario: First fetch ever fails

- **Given** an empty cache and an unreachable JWKS endpoint
- **When** keys are requested
- **Then** an empty collection is returned, which the verifier turns into `SigningKeysUnavailable`

#### Scenario: JWKS with no usable keys is not cached

- **Given** a JWKS document containing only encryption keys
- **When** keys are requested twice
- **Then** both calls hit the endpoint, so a corrected document takes effect immediately rather than after the TTL

#### Scenario: Cancellation

- **Given** a cancelled `CancellationToken`
- **When** keys are requested
- **Then** `OperationCanceledException` propagates and `LastFetchError` is not overwritten

### Requirement: Any secret provider exposes multi-field secrets through a single default projection

The system SHALL give `ISecretProvider` a default `GetSecretPairsAsync` that calls `GetSecretAsync` and
returns either null (key absent) or a single-entry dictionary `{ "value" → secret }`. Implementations with
genuinely multi-field secrets SHALL override it. `AzureKeyVaultSecretProvider` SHALL re-declare that same
single-entry body as a public member so it is callable on the concrete type as well as through the
interface.

#### Scenario: Single-valued provider

- **Given** any `ISecretProvider` that does not override the member and a stored secret `"db/password" = "pw"`
- **When** `GetSecretPairsAsync("db/password")` is called
- **Then** `{ ["value"] = "pw" }` is returned

#### Scenario: Missing key

- **Given** a key that does not exist
- **When** `GetSecretPairsAsync` is called
- **Then** null is returned, distinguishing "absent" from "present but empty"

### Requirement: An in-memory secret provider serves local and configured secrets

The system SHALL provide `InMemorySecretProvider` (TASK-532), a flat (`IsHierarchical` false), case-sensitive,
read-write `ISecretProvider` over a dictionary, seedable from any key/value sequence such as
`IConfiguration.AsEnumerable(makePathsRelative: true)`, skipping entries whose value is null. `ListSecretsAsync`
SHALL answer the full names that start with the path, ordered.

#### Scenario: Seeded from configuration

- **Given** pairs `db = null`, `db:password = p1`, `api-key = k1`
- **When** the provider is built from them
- **Then** `db:password` reads `p1`, `db` reads null, and the listing is `api-key`, `db:password`

### Requirement: The Vault provider speaks KV v1 and KV v2 with per-request credentials

The system SHALL build every Vault request as an absolute URI against `VaultSettings.Address` (trailing
slash normalised) and attach `X-Vault-Token` and `X-Vault-Namespace` as **per-request** headers, so a
caller-supplied `HttpClient` is never mutated; only a client the provider created itself SHALL have its
`Timeout` set from `TimeoutSeconds`. The constructor SHALL throw `ArgumentOutOfRangeException` when
`VaultSettings.KvVersion` is neither 1 nor 2. Read/write paths SHALL be `{MountPath}/data/{key}` for
`KvVersion == 2` and `{MountPath}/{key}` otherwise; delete SHALL use `{MountPath}/metadata/{key}` for v2 and
`{MountPath}/{key}` otherwise; write payloads SHALL be `{ data: { value } }` for v2 and `{ value }` for v1.
A `404` SHALL yield null from the read paths and SHALL be tolerated by delete; any other non-success status
SHALL throw via `EnsureSuccessStatusCode`.

The system SHALL place the key (and a list path) into the URL one `/`-separated segment at a time, each
escaped with `Uri.EscapeDataString`, so `/` keeps its meaning of nesting and every other character is data. A
key with an empty, `.` or `..` segment SHALL be refused with `ArgumentException` before any request is sent,
because dot segments are resolved by `new Uri(base, path)` and would address another Vault endpoint. A list
path has its trailing `/` trimmed first (a folder name from a listing ends with one), and an empty list path
lists the mount root.

#### Scenario: Path traversal in a key is refused

- **Given** any `VaultSecretProvider`
- **When** `DeleteSecretAsync("../../sys/policy/x")` is called
- **Then** `ArgumentException` is thrown and no request reaches Vault

#### Scenario: Query characters in a key are data

- **Given** KV v2
- **When** `GetSecretAsync("app/a?b")` is called
- **Then** the request path is `{mount}/data/app/a%3Fb` — the `?` does not start a query string

#### Scenario: Two providers over one shared HttpClient

- **Given** one `HttpClient` injected into two `VaultSecretProvider` instances with different tokens
- **When** both issue requests
- **Then** each request carries its own `X-Vault-Token` and neither provider changed the client's `Timeout` or default headers

#### Scenario: Deleting an absent secret

- **Given** a key that does not exist
- **When** `DeleteSecretAsync(key)` is called
- **Then** the 404 is swallowed and the call completes successfully

#### Scenario: Absent secret read

- **Given** a key that does not exist
- **When** `GetSecretAsync(key)` is called
- **Then** null is returned

#### Scenario: Unsupported KV version

- **Given** `VaultSettings` with `KvVersion = 3`
- **When** a `VaultSecretProvider` is constructed
- **Then** `ArgumentOutOfRangeException` is thrown

#### Scenario: Health probe answers failures, not the caller's cancellation

- **Given** an unreachable Vault address, or a request that times out
- **When** `IsHealthyAsync()` is called
- **Then** `false` is returned
- **And** when the caller's own token is cancelled, `OperationCanceledException` propagates instead

### Requirement: Vault responses are parsed defensively for KV v2 and KV v1

The system SHALL, for `KvVersion == 2`, tolerate a `200` whose body lacks `data` or the inner `data` node by
returning a `SecretResult` with an empty `Value` (from `GetSecretWithMetadataAsync`) or null (from
`GetSecretPairsAsync`). `Version`, `CreatedAt` and custom metadata SHALL be read from `data.metadata` when
present, and `UpdatedAt` SHALL be populated only from a real `updated_time`/`mtime` field — never copied from
`created_time`. For `KvVersion == 1`, `ParseKv1Response` SHALL likewise return a `SecretResult` with an empty
`Value` when the body lacks `data` or `data` is not a JSON object.

#### Scenario: Malformed KV2 body

- **Given** `KvVersion = 2` and a 200 response body of `{}`
- **When** `GetSecretWithMetadataAsync(key)` is called
- **Then** a `SecretResult` with `Value == ""` is returned

#### Scenario: Malformed KV1 body

- **Given** `KvVersion = 1` and a 200 response body of `{}`
- **When** `GetSecretWithMetadataAsync(key)` is called
- **Then** a `SecretResult` with `Value == ""` is returned and nothing is thrown

#### Scenario: No update timestamp in KV2 metadata

- **Given** KV2 metadata that carries only `created_time`
- **When** the secret is read
- **Then** `CreatedAt` is set and `UpdatedAt` is null

#### Scenario: Non-string field values are JSON-stringified

- **Given** a KV2 secret whose fields include `"port": 5432` and `"tls": null`
- **When** `GetSecretPairsAsync` is called
- **Then** `"port"` maps to `"5432"` and `"tls"` maps to `""`

### Requirement: The Azure Key Vault provider authenticates with cached client credentials

The system SHALL require a non-empty `VaultUri` at construction (`ArgumentException` otherwise) and SHALL,
on the first request, obtain an OAuth2 token from
`https://login.microsoftonline.com/{TenantId}/oauth2/v2.0/token` with `grant_type=client_credentials` and
scope `https://vault.azure.net/.default`, throwing `InvalidOperationException` when `TenantId`, `ClientId`
or `ClientSecret` is missing. It SHALL cache the token, reusing it until 5 minutes before its `expires_in`
expiry (defaulting to 3600 seconds when the response omits it), guarding the refresh with a
`SemaphoreSlim` double-check. It SHALL call the Key Vault REST API at api-version 7.4 with a
`Bearer` header, treat `404` as null (read) / empty (list) / success (delete), and dispose only an
`HttpClient` it created itself. `AzureKeyVaultSettings` SHALL alias `RemoteSettings` members —
`VaultUri`↔`Location`, `TenantId`↔`Name`, `ClientId`↔`UserName`, `ClientSecret`↔`Password` — assigning null to
`TenantId`, `ClientId` or `ClientSecret` stores the empty string.

#### Scenario: Missing credentials surface at first use, not at construction

- **Given** settings with only `VaultUri` set
- **When** the provider is constructed and then `GetSecretAsync("k")` is called
- **Then** construction succeeds and the call throws `InvalidOperationException` naming TenantId, ClientId and ClientSecret

#### Scenario: Missing vault URI

- **Given** settings with an empty `VaultUri`
- **When** the provider is constructed
- **Then** `ArgumentException("VaultUri is required")` is thrown

#### Scenario: Token reuse

- **Given** a token obtained with `expires_in = 3600`
- **When** two secret reads happen a minute apart
- **Then** only one token request is issued

#### Scenario: Malformed secret id in a list response

- **Given** a list response whose `id` is a relative or malformed URI
- **When** `ListSecretsAsync()` is called
- **Then** that entry is skipped (name resolves to null) instead of a `UriFormatException` escaping

### Requirement: A desktop application keeps secrets in the operating system's per-user store

`DesktopSecretProvider.ForCurrentUser(appName)` SHALL return the current user's secret store for one application, its keys
stored under `"{appName}/"` (TASK-1156, asked by Latent; the user's decisions: Credential Manager on Windows, Linux and
macOS as follow-ups TASK-1161 / TASK-1162). On Windows it SHALL be a `WindowsCredentialSecretProvider`: each secret a
generic credential in Credential Manager, persisted per user on this machine. It SHALL answer as the in-memory provider:
a missing key reads null and deletes as nothing, the list is the keys under a path in ordinal order, `IsHierarchical` is
false. Keys SHALL ignore case, each stored under one lower-cased target name (Credential Manager's own matching of names
differing only in case was measured inconsistent), with the key as last written returned by the list. A value over 2560
bytes of UTF-8 SHALL be refused, never truncated. On any other platform `ForCurrentUser` SHALL refuse with
`PlatformNotSupportedException` naming the platform, never falling back to a file or to memory.

#### Scenario: A secret round-trips through Credential Manager

- **Given** Windows and `ForCurrentUser("App")`
- **When** a key is set, overwritten, read with metadata, listed and deleted
- **Then** the read gives the last value with its last-written time and target, the list gives the app's keys only, and a
  second delete does nothing

#### Scenario: The field cipher's master secret is generated once

- **Given** an empty store
- **When** an application opens its `FieldCipher` twice, generating the master secret only when it is missing
- **Then** the second opening reuses the stored master secret, of at least `MinimumMasterSecretBytes`

#### Scenario: Another platform is refused by name

- **Given** Linux or macOS
- **When** `ForCurrentUser` is called
- **Then** `PlatformNotSupportedException` says only Windows is supported and that it does not fall back

### Requirement: Azure Key Vault secret ids are recognised only as https URLs unless explicitly widened

The system SHALL treat a secret `id` returned by the vault as a secret id only when it parses as an absolute
URI **and** its scheme is `https`; `http` SHALL additionally be accepted only when
`AzureKeyVaultSettings.AllowInsecureSecretIds` is true (default `false`). Any other id — relative, malformed,
`file:`, `ftp:`, or `http:` with the switch off — SHALL yield a null secret name (the entry is skipped by
`ListSecretsAsync`) and a null `Version` (from `GetSecretWithMetadataAsync`), rather than an exception. When
`AllowInsecureSecretIds` is true the provider SHALL emit a `Trace.TraceWarning` at construction and SHALL
report it through `AzureKeyVaultSecretProvider.InsecureSecretIdsAllowed`. The switch affects only id parsing;
it does not change which URI the vault is reached over.

#### Scenario: A leading-slash id is not a secret id on any platform

- **Given** a list response whose `id` is `/secrets/relative-only`, which parses as an absolute `file:` URI on
  Linux
- **When** `ListSecretsAsync()` is called
- **Then** the entry is skipped, because its scheme is not `https` — the name `relative-only` is never
  returned

#### Scenario: An http secret id is rejected by default

- **Given** default settings and a list response whose `id` is `http://vault.local/secrets/name`
- **When** `ListSecretsAsync()` is called
- **Then** the entry is skipped

#### Scenario: The insecure switch opens http ids and announces itself

- **Given** settings with `AllowInsecureSecretIds = true`
- **When** the provider is constructed and `ListSecretsAsync()` returns an `http://…/secrets/name` id
- **Then** a trace warning was written at construction, `InsecureSecretIdsAllowed` is true, and `name` is
  returned

### Requirement: Azure Key Vault secret names are refused unless they are Key Vault names

The system SHALL, before building the `secrets/{name}` route for `GetSecretAsync`, `GetSecretWithMetadataAsync`,
`SetSecretAsync` and `DeleteSecretAsync`, require the name to be 1–127 characters of ASCII letters, digits
and `-`, throwing `ArgumentException` otherwise. The name is refused rather than escaped, because nothing
outside that alphabet names a secret, and an unescaped `/`, `..`, `?` or `&` would otherwise select a version
segment, another route, or extra query parameters.

#### Scenario: A slash would become the version segment

- **Given** any `AzureKeyVaultSecretProvider`
- **When** `DeleteSecretAsync("db/1234")` is called
- **Then** `ArgumentException` is thrown and no request is sent

#### Scenario: A valid name

- **Given** the name `App-Db-Password`
- **When** `GetSecretAsync("App-Db-Password")` is called
- **Then** the request goes to `{VaultUri}/secrets/App-Db-Password?api-version=7.4`

### Requirement: Secret listing scoping differs between the Vault and Azure Key Vault providers

The system SHALL make `VaultSecretProvider.ListSecretsAsync(path)` issue a `LIST` against
`{MountPath}[/metadata]/{path}` and return the server-side `data.keys` for that KV folder, whereas
`AzureKeyVaultSecretProvider.ListSecretsAsync(path)` SHALL always request the vault-wide
`secrets?api-version=7.4` collection and filter the extracted names client-side with
`StartsWith(path, OrdinalIgnoreCase)`. The `path` argument therefore means "KV folder" for Vault and "secret
name prefix" for Azure Key Vault. `ISecretProvider.IsHierarchical` SHALL state which: its default is `true`
(names are a tree and a listing answers children relative to the path), and `AzureKeyVaultSecretProvider`
SHALL answer `false` (names are flat and a listing answers full names).

The Azure Key Vault listing SHALL follow every `nextLink` until a page has none, accumulating the names of
all pages. It SHALL follow a `nextLink` only when it starts (case-insensitively) with the vault's own base
URI — any other throws `InvalidOperationException` without being requested, so the access token is never
sent elsewhere — and SHALL throw `InvalidOperationException` for a `nextLink` already read. A `404` on any
page SHALL end the listing with the names gathered so far.

#### Scenario: Listing a Vault folder

- **Given** KV v2 with secrets under `projects/myapp`
- **When** `ListSecretsAsync("projects")` is called
- **Then** the request is a `?list=true` GET on `{mount}/metadata/projects` and the returned names are that folder's children

#### Scenario: Listing an Azure Key Vault prefix

- **Given** a vault with secrets `App-Db`, `App-Api` and `Other`
- **When** `ListSecretsAsync("App-")` is called
- **Then** all secrets are enumerated over the wire and `{ "App-Db", "App-Api" }` is returned

#### Scenario: A vault larger than one page

- **Given** a first list page carrying `App-Db` and a `nextLink` on the same vault, whose page carries `App-Api` and no `nextLink`
- **When** `ListSecretsAsync("App-")` is called
- **Then** both pages are requested and `{ "App-Db", "App-Api" }` is returned

#### Scenario: A nextLink pointing outside the vault

- **Given** a list page whose `nextLink` is `https://elsewhere.example/secrets?...`
- **When** `ListSecretsAsync()` is called
- **Then** `InvalidOperationException` is thrown and no request is sent to that address

#### Scenario: Empty vault

- **Given** a vault that returns 404 for the list endpoint
- **When** `ListSecretsAsync()` is called on either provider
- **Then** an empty list is returned rather than an exception

### Requirement: Secrets projected into IConfiguration fail open

The system SHALL make `SecretConfigurationProvider.Load` and `LocalVaultConfigurationProvider.Load` catch
every exception — at the top level, while reading a path's pairs, and while listing a path's children — and
report it through the injectable `Action<string>` diagnostics sink (default `Console.WriteLine`), leaving the
affected configuration keys absent. A provider outage or auth failure therefore yields an empty
configuration section rather than a failed startup, and consumers must validate the presence of secrets they
require.

#### Scenario: Vault down at startup

- **Given** a registered secret configuration source whose provider throws on every call
- **When** the configuration is built
- **Then** the build succeeds, the diagnostics sink receives a message naming the path, and the keys are missing from configuration

#### Scenario: Listing fails but the path itself read fine

- **Given** a path whose pairs read successfully but whose child listing throws
- **When** `Load` runs
- **Then** the path's own keys are present, a listing warning is reported, and recursion stops there

### Requirement: Secret keys are flattened into configuration paths with a `--` separator convention

The system SHALL trim leading/trailing `/` from the configured path, prefix child keys with the accumulated
path prefix joined by `ConfigurationPath.KeyDelimiter`, and rewrite every `--` occurrence in the resulting
key to that delimiter — so a Vault field `Security--DevCertificate--Fingerprint` becomes
`config["Security:DevCertificate:Fingerprint"]`. `SecretConfigurationProvider` SHALL recurse into child
paths only when `recursive` is true (its default), skipping empty child names and trimming a trailing `/`
from each; `LocalVaultConfigurationProvider` SHALL always recurse.

For a provider whose `IsHierarchical` is false (Azure Key Vault), `SecretConfigurationProvider` SHALL NOT walk
children. It SHALL load the secret named by the path itself (when the path is non-empty) at the root prefix,
and — only when `recursive` is true — list once with the path as a name prefix and load every listed name
of the form `{path}--{rest}` (any name when the path is empty) at the prefix `rest` with each `--` read as a
level; a listed name that merely starts with the path without the `--` separator, or equals `{path}--`, is
skipped. A listing failure is reported through the diagnostics sink as
`"SecretConfiguration: warning listing '{path}': …"` and ends the load.

#### Scenario: Nested field name

- **Given** a secret path whose pairs include the key `Security--DevCertificate--Fingerprint`
- **When** the configuration is loaded
- **Then** `config["Security:DevCertificate:Fingerprint"]` holds its value

#### Scenario: Non-recursive registration

- **Given** `AddSecretConfiguration(provider, "app", recursive: false)`
- **When** the configuration is loaded
- **Then** only `app`'s own pairs are read and `ListSecretsAsync` is never called

#### Scenario: Nested folder becomes a nested key

- **Given** a KV folder `app` containing a child `db` with a field `password`
- **When** the recursive load runs
- **Then** `config["app:db:password"]`'s value is present — the child prefix is joined with the delimiter

#### Scenario: Flat provider under a path

- **Given** an Azure Key Vault provider holding `app--db--password = "pw"` and `apple = "x"`, registered with `AddSecretConfiguration(provider, "app")`
- **When** the configuration is loaded
- **Then** the vault is listed once, `config["db:password:value"]` is `"pw"` (the provider's single-field `value` pair under the level `db:password`), and `apple` is not loaded

### Requirement: LocalVault configuration is opt-in by environment variable and ordered by specificity

The system SHALL make `AddLocalVaultConfiguration` a no-op unless the `LOCAL_VAULT_ENABLED` environment
variable equals `"true"` case-insensitively, SHALL throw `ArgumentException` for a null/whitespace project
name, and SHALL report "LocalVault: token is empty — skipping." and return unchanged when no token was
resolved. Option values SHALL be resolved as "explicit value, else environment variable
(`LOCAL_VAULT_TOKEN` / `_ADDR` / `_USER` / `_DOMAIN` / `_ENVIRONMENT`), else fallback", with `Url` falling
back to `http://localhost:8200`, and `User`/`Domain`/`Environment` lower-cased — resolved into a copy, so the
caller's `LocalVaultOptions` instance is never written to. Each registered source SHALL build a provider that creates
its own `VaultSecretProvider` from the resolved settings and disposes it when the configuration root disposes the
provider; a `LocalVaultConfigurationSource` constructed over a caller's `VaultSecretProvider` leaves that client to the
caller. Sources SHALL be registered
in this order, so later ones override earlier: `projects/defaults`, `projects/defaults.{env}`,
`projects/{project}`, `projects/{project}.{env}`, and — only when a user is set —
`users/{user}/{project}`, `users/{user}/{project}.{env}`; each prefixed by `{domain}/` when a domain is set,
and `.{env}` variants emitted only when an environment is set. The project name SHALL be lower-cased.

#### Scenario: Disabled by default

- **Given** `LOCAL_VAULT_ENABLED` unset
- **When** `AddLocalVaultConfiguration(builder, "MyApp")` is called
- **Then** the builder is returned untouched and no Vault traffic occurs

#### Scenario: Enabled without a token

- **Given** `LOCAL_VAULT_ENABLED=true` and no token anywhere
- **When** the extension is called
- **Then** the diagnostics sink receives the skip message and no source is added

#### Scenario: Full scope

- **Given** `LOCAL_VAULT_ENABLED=true`, a token, `LOCAL_VAULT_DOMAIN=Acme`, `LOCAL_VAULT_ENVIRONMENT=Staging`, `LOCAL_VAULT_USER=Fero` and project `"MyApp"`
- **When** the extension is called
- **Then** six sources are added in order: `acme/projects/defaults`, `acme/projects/defaults.staging`, `acme/projects/myapp`, `acme/projects/myapp.staging`, `acme/users/fero/myapp`, `acme/users/fero/myapp.staging`

#### Scenario: No environment configured

- **Given** the same setup with `LOCAL_VAULT_ENVIRONMENT` unset
- **When** the extension is called
- **Then** the `.{env}` variants are omitted, leaving three sources

#### Scenario: Empty project name

- **Given** `LOCAL_VAULT_ENABLED=true`
- **When** `AddLocalVaultConfiguration(builder, "  ")` is called
- **Then** `ArgumentException("Project name is required.")` is thrown

#### Scenario: Caller's options are not rewritten

- **Given** a `LocalVaultOptions { Domain = "Acme" }` passed in, and `LOCAL_VAULT_TOKEN` set
- **When** the extension is called
- **Then** the passed instance still reads `Domain = "Acme"` and `Token` unset; only the resolved copy is lower-cased and filled from the environment

### Requirement: Configuration-source registration guards its arguments

The system SHALL throw `ArgumentNullException` from `AddSecretConfiguration` (both overloads) and both
`AddVaultPath` overloads when the builder, the provider/client, or the paths enumerable is null, and from
`SecretConfigurationSource` / `LocalVaultConfigurationSource` / their providers when the provider, client or (for the
settings-based `LocalVaultConfigurationSource`) settings is null. A null path SHALL be normalised to the empty string
rather than rejected.

#### Scenario: Null provider

- **Given** a valid builder
- **When** `AddSecretConfiguration(builder, null!, "app")` is called
- **Then** `ArgumentNullException` is thrown before any source is added

#### Scenario: Null path is the root

- **Given** a valid provider
- **When** a source is constructed with a null path
- **Then** the path becomes `""` and the provider loads from the root

### Requirement: Role and permission abstractions are user-id keyed and tenant-aware

The system SHALL define `IRoleProvider` (`GetRolesAsync`, `IsInRoleAsync`) and `IPermissionChecker`
(`HasPermissionAsync`, `GetPermissionsAsync`) keyed by a `Guid` user id, and
`IUserPermissionResolver.GetAsync(userId, tenantId)` for request-time resolution, whose `GetRolesAsync`
default returns an empty set so implementations may supply only permissions. `AuthorizationContext` SHALL
answer `IsInRole` by plain membership over its `Roles` list, and `HasPermission` by membership of the permission
or of the wildcard `"*"` in its `Permissions` list, as `ClaimsPermissionChecker` does. It has no access to
`BirkoSecurityOptions`, so it honours `"*"` whatever `WildcardPermissionEnabled` says; whoever fills `Permissions`
decides whether `"*"` is in it.

#### Scenario: AuthorizationContext honours the wildcard

- **Given** an `AuthorizationContext` whose `Permissions` is `["*"]`
- **When** `HasPermission("users:read")` is called
- **Then** `true` is returned

#### Scenario: Resolver that supplies permissions only

- **Given** an `IUserPermissionResolver` implementing just `GetAsync`
- **When** `GetRolesAsync(userId, tenantId)` is called
- **Then** the interface default returns an empty set

### Requirement: The grant role table is validated once and refuses anything undeclared

The system SHALL make `GrantOptions.Build()` produce an immutable `GrantRoleTable`, throwing
`GrantConfigurationException` (an `InvalidOperationException`) when a role, action or resource-type name is
null or whitespace, equals the reserved `"*"`, or contains `':'`; when a role or resource type is declared
twice; when a role allows no actions; when a resource type has an undefined `ResourceVisibility`; when no
resource type is declared; when `ShareAction` (default `"share"`) is allowed by no role; or when `OwnerRole`
(default `"owner"`) is undeclared or does not allow the share action. Names compare ordinally. A resource type
declared without a visibility SHALL be `ResourceVisibility.Granted`. Every later lookup of an undeclared role
(`ActionsOf`, `RequireRole`), action (`Allows`, `RequireAction`) or resource type (`VisibilityOf`,
`RequireResourceType`) SHALL throw `GrantConfigurationException` rather than answer "no". A role or type read back
from a STORED grant is looked up with the non-throwing `IsRole` / `IsResourceType` instead (TASK-641): a stored grant
whose role is no longer declared SHALL grant nothing, and `StaleGrantDetector.FindAsync(store, table)` SHALL list every
stored grant whose role or resource type is undeclared (the reserved admin grant excepted), so the retirement is
reported rather than thrown at the user it affects.

#### Scenario: A stored grant whose role was retired grants nothing

- **Given** a user holding a grant on `presentation` A whose role has since been removed from the table, a type-wide
  `viewer` grant, and `owner` on B
- **When** `CanAsync` asks about A or B, `ListResourcesAsync(user, "presentation", "read")` runs, or an owner of A
  replaces or revokes the stale grant
- **Then** nothing throws: the stale grant contributes no actions (A answers from the `viewer` grant alone), the
  listing leaves it out, and the owner needs only `share` and the new role's actions. `StaleGrantDetector` lists it
  with `RoleNotDeclared`. Measured before (TASK-641): `CanAsync` on A, every `CanAsync` of the type for a type-wide
  stale grant, and every listing of the type threw `GrantConfigurationException`

#### Scenario: A typo in an action name fails loudly

- **Given** a table whose roles allow `read`, `edit`, `delete` and `share`
- **When** `CanAsync(user, "presentation", id, "raed")` is called
- **Then** `GrantConfigurationException` is thrown — not `false`

#### Scenario: A colon inside a name

- **Given** `new GrantOptions().DefineRole("owner", "share", "b:c")`
- **When** `Build()` is called
- **Then** `GrantConfigurationException` is thrown, because `"{type}:{action}"` permission strings could otherwise collide across types

#### Scenario: The owner role cannot share

- **Given** `DefineRole("owner", "read")` and `DefineRole("admin", "read", "share")`
- **When** `Build()` is called
- **Then** `GrantConfigurationException` says the owner role must allow the share action

### Requirement: A grant check counts admins, type-wide grants and grants on exactly that resource

The system SHALL make `GrantService.CanAsync(user, type, resourceId, action, tenant)` return `true` when the
`IGrantAdminSource` (default `BootstrapAdminGrantSource`) says the user is an admin in that tenant scope, and
otherwise when the union of the actions of the user's grants on that type — type-wide grants
(`ResourceId == null`) plus grants whose `ResourceId` equals `resourceId` — contains the action. With
`resourceId` null only type-wide grants count. `ResourceVisibility` SHALL never change the answer. Nothing is
cached, so a revoke takes effect on the next check. A stored grant whose role is no longer declared contributes
no actions to the check (TASK-641); a resource type or action the caller passes in that is undeclared still throws
`GrantConfigurationException`.

#### Scenario: Type-wide grant

- **Given** a user holding `viewer` (allows `read`) on `presentation` with `ResourceId = null`
- **When** `CanAsync(user, "presentation", anyId, "read")` is called
- **Then** it returns `true`

#### Scenario: A grant on another resource does not count

- **Given** a user holding `editor` on presentation A only
- **When** `CanAsync(user, "presentation", B, "edit")` is called
- **Then** it returns `false`

#### Scenario: Create-style check with no resource

- **Given** a user holding `owner` on presentation A only
- **When** `CanAsync(user, "presentation", null, "edit")` is called
- **Then** it returns `false`, because only type-wide grants count when no resource is named

### Requirement: Grant queries scope tenants explicitly and render null as an explicit null test

The system SHALL take the tenant as an explicit argument on every `IGrantService` method and never read an
ambient tenant. Reads and checks (`ListForUserAsync`, `ListTypeWideForUserAsync`, `ListForResourceAsync`,
`HasAdminGrantAsync`) SHALL be "in scope": with a tenant, untenanted grants plus that tenant's; with none,
untenanted grants only — a tenant-bound grant never matches outside its tenant. A grant's identity
(`GetExactAsync`, update/delete by key) and the last-owner and last-admin counts SHALL be "exact": the tenant
and resource columns equal the arguments, null included. Every predicate SHALL be built by
`GrantPredicates` with a separate branch for a null argument, so a null is always an explicit `== null` term
and never a comparison against a null variable, which SQL would read as match-nothing.

#### Scenario: Untenanted grant applies in every tenant

- **Given** a user's untenanted `editor` grant on presentation A
- **When** `CanAsync(user, "presentation", A, "edit", tenantGuid: T)` is called
- **Then** it returns `true`

#### Scenario: Tenant-bound grant does not leak

- **Given** a user's `editor` grant on presentation A in tenant T1
- **When** `CanAsync(user, "presentation", A, "edit", tenantGuid: T2)` or `CanAsync(…, tenantGuid: null)` is called
- **Then** it returns `false`

### Requirement: Listing reports type-wide reach separately from exact ids

The system SHALL make `ListResourcesAsync(user, type, action, tenant)` return `GrantedResources(true, [])`
for an admin, and otherwise consider only the user's in-scope grants on that type whose role allows the
action: `AllOfType` is true when any of them is type-wide, and `Ids` lists the distinct resource ids of the
exact ones. `ListGranteesAsync(type, resourceId, tenant)` SHALL return every in-scope grant on that resource
or type-wide on its type, each flagged `IsTypeWide` when its `ResourceId` is null.

#### Scenario: Type-wide grant without the action

- **Given** a user holding a type-wide role on `presentation` that does not allow `read`, and `viewer` on presentation A
- **When** `ListResourcesAsync(user, "presentation", "read")` is called
- **Then** `AllOfType` is false and `Ids` is `[A]`

#### Scenario: Admin

- **Given** an admin
- **When** `ListResourcesAsync` is called
- **Then** `AllOfType` is true and `Ids` is empty — "no ids" does not mean "nothing"

### Requirement: Granting needs the share action and every action of the role, and never escalates

The system SHALL let a non-admin caller write or remove a grant on (type, resource, tenant) only when the
caller's own effective actions there include `ShareAction` — otherwise `GrantRefusedException` with
`GrantErrorCodes.NotAuthorized` — and include every required action — otherwise `GrantRefusedException`
with `GrantErrorCodes.Escalation` naming the missing ones. `AuthorizeGrantAsync` SHALL require the role's
actions; `GrantAsync` SHALL require the union of the new role's actions and, when the user already holds a
grant with that exact key, the replaced role's; `RevokeAsync` SHALL require the removed role's actions, except
that a caller removing their own grant needs nothing. An admin passes every rule, and for an admin the
required set is never resolved, so an admin can still act on an invitation whose role was retired. A replaced or
removed STORED role that is no longer declared requires no actions (it grants none, TASK-641), so a non-admin with
`share` may replace or remove such a grant too; a role the caller passes in is still refused when undeclared.
`GrantAsync` SHALL create the grant (`GrantedBy` = caller, `CreatedAt` from the clock) or, when the key
exists with a different role, update `Role` and `GrantedBy` by the key — every row with that key; the same
role writes nothing. `RevokeAsync` SHALL delete every row with the key and return `false` when none existed.
`Guid.Empty` as a resource id SHALL be refused with `ArgumentException` (null means type-wide). The reserved
admin grant cannot be written or removed here, since `"*"` is never a declared type.

#### Scenario: Editor tries to make someone an owner

- **Given** a caller holding a role with `read`, `edit` and `share` on presentation A, and `owner` allowing also `delete`
- **When** `GrantAsync(caller, other, "presentation", A, "owner")` is called
- **Then** `GrantRefusedException` with `Code = "Grant.Escalation"` is thrown, naming `delete`

#### Scenario: Caller without share

- **Given** a caller holding `editor` (no `share`) on presentation A
- **When** `GrantAsync(caller, other, "presentation", A, "viewer")` is called
- **Then** `GrantRefusedException` with `Code = "Grant.NotAuthorized"` is thrown

#### Scenario: Leaving a resource

- **Given** a user holding `viewer` on presentation A and no share right
- **When** `RevokeAsync(user, user, "presentation", A)` is called
- **Then** the grant is deleted and `true` is returned

### Requirement: A resource is never left without an owner

The system SHALL refuse, with `GrantRefusedException` and `GrantErrorCodes.LastOwner`, a `GrantAsync` that
replaces an owner's role on a specific resource, or a `RevokeAsync` that removes an owner grant on a specific
resource, when the exact-key count of owner grants there is at most one. Because that count cannot be
serialised across processes, the system SHALL re-count after the write with `CancellationToken.None` and,
finding zero owners, compensate — restore the previous role and `GrantedBy`, or re-create the deleted grant
as a new record with a fresh identity — and then throw `LastOwner`. Type-wide owner grants are not protected
by this rule.

#### Scenario: Sole owner demotes themselves

- **Given** presentation A whose only owner is U
- **When** `GrantAsync(U, U, "presentation", A, "viewer")` is called
- **Then** `GrantRefusedException` with `Code = "Grant.LastOwner"` is thrown and U is still owner

#### Scenario: Concurrent removal in another process

- **Given** two owners of A, each removed at once by a different process, both passing the pre-check
- **When** the second delete finds zero owners on its re-count
- **Then** that process re-creates its deleted owner grant and throws `LastOwner`

### Requirement: Redeeming upgrades but never downgrades, and creators claim only unowned resources

The system SHALL make `GrantAtLeastAsync` return the existing grant unchanged, without authorizing or
writing, when its role's actions are a superset of the requested role's; throw `GrantRefusedException` with
`GrantErrorCodes.RoleConflict` when neither action set contains the other; and otherwise authorize and write
the requested role as `GrantAsync` would — the coverage decision and the write under one resource lock.
`GrantOwnerOnCreateAsync(user, type, resourceId, tenant)` SHALL perform no authorization check, refuse
`Guid.Empty` with `ArgumentException`, return an existing owner grant of that user unchanged, refuse with
`GrantErrorCodes.NotAuthorized` when the resource already has any other owner, upgrade the user's existing
non-owner grant to the owner role, or else create an owner grant with `GrantedBy = null`.

#### Scenario: Invitation for less than the user holds

- **Given** a user who is `owner` of A and an invitation granting `viewer` on A
- **When** `GrantAtLeastAsync(inviter, user, "presentation", A, "viewer")` runs
- **Then** the owner grant is returned unchanged and nothing is written

#### Scenario: Claiming someone else's resource

- **Given** presentation A owned by U
- **When** `GrantOwnerOnCreateAsync(V, "presentation", A)` is called
- **Then** `GrantRefusedException` with `Code = "Grant.NotAuthorized"` is thrown

### Requirement: Admins hold a reserved grant, and the last admin of a scope cannot be removed

The system SHALL treat a user as an admin, through `BootstrapAdminGrantSource`, when they hold the reserved
grant `{ResourceType = "*", ResourceId = null, Role = "*"}` in tenant scope — an untenanted one is an admin in
every tenant. `AdminGrantService.RevokeAdminAsync(caller, user, tenant)` SHALL require the caller to be an
admin in that scope unless removing themselves (`GrantErrorCodes.NotAuthorized` otherwise), return `false`
when the user holds no admin grant with exactly that tenant, and refuse with `GrantErrorCodes.LastAdmin` when
the admins administering the scope — the exact-tenant admin grants plus, for a tenant, the untenanted ones —
number at most one; after deleting it SHALL re-count with `CancellationToken.None` and, finding none,
re-create the grant and throw `LastAdmin`.

#### Scenario: Tenant admin removable while a global admin exists

- **Given** tenant T with one tenant admin A and one untenanted admin G
- **When** `RevokeAdminAsync(G, A, T)` is called
- **Then** A's grant is removed and `true` is returned

#### Scenario: Last global admin

- **Given** a single untenanted admin G
- **When** `RevokeAdminAsync(G, G, null)` is called
- **Then** `GrantRefusedException` with `Code = "Grant.LastAdmin"` is thrown

### Requirement: Invitations are authorized like a grant and store only the token's hash

The system SHALL make `InvitationService.CreateAsync` normalise the email by trimming and folding only ASCII
`A–Z` to lower case, refuse with `ArgumentException` an email that is not ASCII-printable without spaces or
does not have exactly one `@` with text on both sides, require the type and role to be declared, authorize
exactly as `AuthorizeGrantAsync`, and store an `Invitation` whose `TokenHash` is the upper-case hex SHA-256 of
a fresh 32-byte base64url token and whose `ExpiresAt` is `now + GrantSignInOptions.InvitationLifetime`
(default 7 days; a non-positive lifetime throws `GrantConfigurationException` at construction). The plaintext
token SHALL be returned once, in `InvitationCreated`, and never stored. `RevokeAsync` SHALL return `false` for
an absent invitation or one that is redeemed, revoked or expired; the inviter may revoke without further
checks and anyone else must pass `AuthorizeGrantAsync` for its role and resource. It SHALL set `RevokedAt`
with a filtered update conditional on the invitation still being unredeemed and unrevoked, and report the
re-read state, not the intent.

#### Scenario: Non-ASCII email refused

- **Given** the email `"Kate@example.com"` (KELVIN SIGN)
- **When** `CreateAsync` is called
- **Then** `ArgumentException` is thrown, so no other mailbox can fold onto this one

#### Scenario: Token is returned once

- **Given** a successful `CreateAsync`
- **When** the stored invitation is read
- **Then** it carries only `TokenHash`, equal to `SHA256(token)` in upper-case hex

### Requirement: A resource's pending invitations can be listed, and a link described without redeeming it

The system SHALL make `InvitationService.ListPendingForResourceAsync(resourceType, resourceId, tenantGuid?)` (TASK-1046)
throw `GrantConfigurationException` for a resource type the role table does not declare, and otherwise return, checking
no caller, every invitation on that resource or type-wide (`ResourceId == null`) that is neither redeemed, revoked nor
expired at the clock's now, in the same tenant scope as a grant listing — with no tenant only untenanted invitations,
with a tenant the untenanted ones and that tenant's — each as a `PendingInvitationEntry` whose `IsTypeWide` is true
exactly when its `ResourceId` is null. `DescribeAsync(token)` SHALL return null for a null, empty or whitespace token or
one whose trimmed SHA-256 hash matches no invitation, and otherwise an `InvitationDescription` carrying only the state,
resource type, resource id, role, tenant and expiry — never the email, the inviter or the token hash — with the state
`Revoked` when revoked, else `Redeemed` when redeemed, else `Expired` when `ExpiresAt <= now`, else `Pending`. Neither
method writes.

#### Scenario: Type-wide and exact invitations are listed together

- **Given** a pending invitation on resource R and a pending type-wide invitation of the same type
- **When** `ListPendingForResourceAsync(type, R)` is called
- **Then** both are returned, the type-wide one with `IsTypeWide = true`

#### Scenario: A used link is described, not redeemed

- **Given** an invitation that was redeemed and is now also past its `ExpiresAt`
- **When** `DescribeAsync` is called with its token
- **Then** the state is `Redeemed`, not `Expired`, and the invitation is unchanged

### Requirement: An invitation is redeemed once, for its own verified email, as its inviter

The system SHALL redeem an invitation under a per-invitation lock by first checking the email — a mismatch
answers `EmailMismatch` before revealing whether it is used, revoked or expired — then its state
(`InvitationRevoked`, `InvitationUsed`, `InvitationExpired` when `ExpiresAt <= now`), then claiming it with a
conditional write that sets `RedeemedAt`/`RedeemedBy` only where it is still unredeemed and unrevoked, and
re-reading to see whose claim stuck. The conditional write SHALL be the store's compare-and-set
(`IAsyncConditionalUpdateStore<Invitation>.UpdateIfAsync`) when the store implements it, and otherwise a filtered
property update; revoking and releasing a claim SHALL use the same conditional write. It SHALL then call
`GrantAtLeastAsync` as the inviter, so the grant rules run again at redemption. A `GrantRefusedException` SHALL be
reported as its code, a `GrantConfigurationException` as `InvitationInvalid`, and in both cases — and on
cancellation, which is rethrown — the claim SHALL be released. Single use across processes holds on a store with the
compare-and-set (SQL, MongoDB, RavenDB, Cosmos DB, Elasticsearch, InMemory within its process); a store without it
gets the filtered update, single use only where the backend runs that as one conditional statement.

#### Scenario: Inviter has lost the share right

- **Given** a pending invitation whose inviter is not an admin and no longer holds `share` on the resource
- **When** the invitee signs in with the verified email
- **Then** the invitation is reported as skipped with `Grant.NotAuthorized` and is left pending

#### Scenario: Retired role

- **Given** a pending invitation whose role was removed from the role table
- **When** it is redeemed
- **Then** it is skipped with `Invitation.Invalid` and nothing is thrown

#### Scenario: Two instances redeem one invitation

- **Given** one pending invitation and two instances, each with its own store over the same backend, both signing in a user with the invitation's email
- **When** both redeem it at once
- **Then** exactly one is granted the role and the other is skipped with `Invitation.Used`

### Requirement: Sign-in makes bootstrap admins and redeems invitations in a fixed order

The system SHALL make `GrantSignInService.OnSignInAsync` first ensure the untenanted admin grant for a
context whose `provider:subject` is listed in `GrantSignInOptions.BootstrapAdmins` (provider compared
trimmed and case-insensitively, subject trimmed and exactly; an entry without both parts throws
`GrantConfigurationException` at construction; writing is idempotent and reported as `AdminGrantWritten`);
then redeem every pending, unexpired invitation for the normalised email except the token's own, skipping
each with `EmailNotVerified` when `EmailVerified` is false and reporting other refusals in `Skipped`; and
last redeem the explicit `InvitationToken`, throwing `GrantRefusedException` — `InvitationNotFound`,
`EmailNotVerified`, or the redemption's code — only for that token, after everything else is written.

#### Scenario: Dead link does not cost the other invitations

- **Given** two pending invitations for the user's verified email and an `InvitationToken` matching nothing
- **When** `OnSignInAsync` runs
- **Then** both invitations are redeemed and written, and then `GrantRefusedException` with `Code = "Invitation.NotFound"` is thrown

#### Scenario: Bootstrap admin by external identity

- **Given** `BootstrapAdmins = ["GitHub:4821337"]`
- **When** a user signs in with `Provider = "github"`, `Subject = "4821337"`
- **Then** `IsBootstrapAdmin` is true and, on the first such sign-in, `AdminGrantWritten` is true

### Requirement: Grant writes on one key are serialised in process

The system SHALL serialise grant writes on one (type, resource, tenant) key, admin writes per tenant scope,
and redemption/revocation per invitation through a process-wide `KeyedLock` shared by every service
instance; an entry SHALL exist only while it is held or awaited and be removed on the last release, and a
cancelled wait SHALL leave no entry behind. Across processes the post-write re-counts above are the only
protection.

#### Scenario: Two services over one store

- **Given** two `GrantService` instances constructed with the public constructor
- **When** both grant on the same resource at once
- **Then** the writes run one after the other, and afterwards no lock entry remains

### Requirement: Grants persist on any backend that can claim atomically, with their lookup indexes

The system SHALL provide `FactoryResourceGrantStore` and `FactoryInvitationStore` (Birko.Security.Grants.Stores) over a
backend's `IStoreFactory`, forwarding every store operation to the factory's store, with lookups as the store
interfaces' default methods; `FactoryInvitationStore` SHALL expose the backend's compare-and-set. Both SHALL refuse,
with `ArgumentException` naming the backend, a factory whose store for `Invitation` does not implement
`IAsyncConditionalUpdateStore<Invitation>` (JSON, XML). The models SHALL carry the BCL `[Table]` (`BirkoResourceGrants`,
`BirkoInvitations`), `[Key]` on `Guid`, `[Required]` (`UserGuid`, `ResourceType`, `Role`; `Email`, `ResourceType`,
`Role`, `TokenHash`) and `[MaxLength(255)]` on the indexed strings. `GrantStoreIndexes.EnsureAsync(factory)` SHALL
initialise both stores and, on a factory that implements `IIndexingStoreFactory`, create any of
`IX_BirkoResourceGrants_User` (UserGuid, ResourceType), `IX_BirkoResourceGrants_Resource` (ResourceType, ResourceId),
`IX_BirkoInvitations_Email` (Email), `IX_BirkoInvitations_Resource` (ResourceType, ResourceId) and the unique
`UX_BirkoInvitations_TokenHash` that is absent, throwing
`InvalidOperationException` naming each one it could not create. No unique index is declared on a grant's (user, type,
resource, tenant) key, which is why updates and deletes go by the key rather than by the entity.

#### Scenario: Idempotent index ensure

- **Given** the indexes already present
- **When** `EnsureAsync` runs again
- **Then** nothing is created and nothing throws

#### Scenario: A backend without a compare-and-set is refused

- **Given** a JSON or XML store factory
- **When** a `FactoryInvitationStore` or `FactoryResourceGrantStore` is built over it
- **Then** `ArgumentException` is thrown naming the backend and `IAsyncConditionalUpdateStore`

#### Scenario: A database the earlier SQL package wrote

- **Given** a SQLite database whose grant and invitation tables the deleted `Birko.Security.Grants.SQL` package wrote, with its indexes and the inline unique token hash
- **When** the factory stores and the grant service run over it
- **Then** its rows are found, new grants are written, and a second invitation with an existing token hash is refused

### Requirement: AddBirkoGrantStores registers the factory grant stores, refusing a backend at registration

The system SHALL make `AddBirkoGrantStores(factory)` (TASK-1042) throw `ArgumentNullException` for a null collection or
factory, build a `FactoryResourceGrantStore` and a `FactoryInvitationStore` over the factory immediately — so a backend
without a compare-and-set (JSON, XML) throws `ArgumentException` at registration — and register them as the singleton
`IResourceGrantStore` and `IInvitationStore`. It SHALL NOT create tables or indexes; `GrantStoreIndexes.EnsureAsync`
does that.

#### Scenario: Both stores resolve

- **Given** an InMemory store factory
- **When** `AddBirkoGrantStores(factory)` is called and the provider is built
- **Then** `IResourceGrantStore` resolves to the same `FactoryResourceGrantStore` each time and `IInvitationStore` to a `FactoryInvitationStore`

#### Scenario: A JSON factory is refused at registration

- **Given** a JSON store factory
- **When** `AddBirkoGrantStores(factory)` is called
- **Then** `ArgumentException` is thrown, saying the `'Json'` store backend cannot hold the grants, before any service is resolved

### Requirement: A health check reports stored grants the role table no longer declares

The system SHALL provide `StaleGrantHealthCheck(store, table)` (TASK-654), throwing `ArgumentNullException` for a
null argument, whose `CheckAsync` runs `StaleGrantDetector.FindAsync` and answers `Healthy` with `Data["stale"] = 0`
when nothing is stale; `Degraded` — never `Unhealthy` — when any stored grant names an undeclared role or resource
type, with `Data` holding `stale` (the full count), `roleNotDeclared`, `resourceTypeNotDeclared` and `staleGrants`
(at most `MaxListed` = 50 descriptions) and a description naming the undeclared roles; and `Degraded` carrying the
exception when the store cannot be read. A cancellation of the caller's own token SHALL propagate. The check never
revokes anything, and the reserved admin grant is never reported.

#### Scenario: A role renamed in configuration

- **Given** stored grants holding role `editor`, which the table no longer declares
- **When** the check runs
- **Then** it answers `Degraded`, `Data["roleNotDeclared"]` counts them, and the description names `'editor'`

#### Scenario: The store cannot be read

- **Given** a grant store that throws on read
- **When** the check runs
- **Then** it answers `Degraded` with that exception, not `Healthy`

### Requirement: RequireGrant answers 401, 404 or 403 by what the caller may know

The system SHALL make `RequireGrant(resourceType, action, routeParam = "id")` add a filter that answers, in order:
a JSON `401` `{ error = "Unauthorized" }` when `ICurrentUser` is unresolvable or unauthenticated, decided before
any lookup; a `401` with `code = "Grant.UnmappedSubject"` when the caller is authenticated but has no `UserGuid`;
a bare `404` when the route value does not parse as a `Guid`; the next filter when `IGrantService.CanAsync` allows
the action (tenant from `ICurrentUser.TenantGuid`, `Guid.Empty` read as no tenant); a bare `404` when the type's
visibility is `Granted`, a resource id was given and the caller may not perform `GrantsAspNetCoreOptions.ReadAction`
(default `read`) on it; and otherwise a JSON `403` `{ error = "Forbidden", required = "{type}:{action}" }`. A
`Public` type and a type-wide check (`routeParam` null) always answer the denial with 403 (rule 65).

#### Scenario: Denied on a Granted resource the caller cannot see

- **Given** a `Granted` type and a caller with no grant on resource A
- **When** an endpoint guarded by `.RequireGrant("presentation", "edit")` is called with A's id
- **Then** a bare 404 is returned, identical to a missing resource

#### Scenario: Denied on a resource the caller may read

- **Given** a caller holding `viewer` (allows `read`) on A
- **When** the same endpoint is called with A's id
- **Then** 403 is returned naming `required = "presentation:edit"`

#### Scenario: Unmapped external subject

- **Given** an authenticated caller whose token subject is a provider's raw id, so `UserGuid` is null
- **When** a `RequireGrant` endpoint is called
- **Then** 401 is returned with `code = "Grant.UnmappedSubject"`

#### Scenario: Unparseable id

- **Given** an authenticated caller
- **When** the endpoint is called with `/presentations/not-a-guid`
- **Then** a 404 is returned and no grant is looked up

### Requirement: RequireGrant validates its declaration when the endpoint is built

The system SHALL throw `ArgumentNullException` from `RequireGrant` for a null resource type or action, and SHALL,
when the endpoint is built (normally the first enumeration of the endpoint data source), throw
`InvalidOperationException` when the route pattern has no parameter named `routeParam` or makes it optional, when no
`GrantRoleTable` is registered (`AddBirkoGrants` not called), and `GrantConfigurationException` when the resource
type, the action or the read action is undeclared. `GrantsAspNetCoreOptions` SHALL default to a new instance when
none is registered. A request that still reaches the filter without the route value SHALL throw
`InvalidOperationException`.

#### Scenario: Optional route parameter

- **Given** `app.MapGet("/p/{id?}", …).RequireGrant("presentation", "read")`
- **When** the endpoint is built
- **Then** `InvalidOperationException` is thrown saying the route makes `id` optional

#### Scenario: Typo in the action

- **Given** `.RequireGrant("presentation", "raed")`
- **When** the endpoint is built
- **Then** `GrantConfigurationException` is thrown, not a per-request 403

### Requirement: AddBirkoGrants registers the grant services over the host's stores

The system SHALL make `AddBirkoGrants(configure, configureSignIn?, configureHttp?)` throw `ArgumentNullException`
for a null collection or configure delegate, build the `GrantRoleTable` immediately (an invalid table fails at
startup), register it, `GrantSignInOptions` and `GrantsAspNetCoreOptions` as singletons, `SystemDateTimeProvider`
only when no `IDateTimeProvider` is registered, `BootstrapAdminGrantSource` as `IGrantAdminSource` only when the
host registered no non-keyed one, and `IGrantService`, `IInvitationService`, `IAdminGrantService` and
`IGrantSignInService` as scoped. The `IResourceGrantStore` and `IInvitationStore` are the host's; resolving a
service without them fails at that moment.

#### Scenario: Invalid role table

- **Given** a configure delegate whose owner role cannot share
- **When** `AddBirkoGrants` is called
- **Then** `GrantConfigurationException` is thrown at registration, not at the first request

#### Scenario: Host admin source kept

- **Given** a host that registered its own `IGrantAdminSource` before `AddBirkoGrants`
- **When** `IGrantService` is resolved
- **Then** it uses the host's source

### Requirement: Grant-aware permission resolution surfaces admin and type-wide grants only

The system SHALL make `WithGrantPermissions()` replace the last non-keyed `IUserPermissionResolver` with
`GrantAwareUserPermissionResolver` over it, keeping its lifetime and disposing a resolver it built from a type or
factory, and replace the `IGrantAdminSource` with `UserPermissionResolverAdminSource` over the host's undecorated
resolver. It SHALL throw `InvalidOperationException` when no resolver is registered, when it was already applied,
or when the host registered its own `IGrantAdminSource`. The decorator SHALL return the host's permissions plus
`"*"` for a holder of the reserved admin grant in scope and `"{type}:{action}"` for every action of each in-scope
type-wide grant, and the host's roles plus `"{type}:{role}"` per such grant. With `BirkoSecurityOptions.WildcardPermissionEnabled = false`
(the registered options, which `WithGrantPermissions` passes to both) the decorator SHALL drop a `"*"` the host
resolver answers and still add `"*"` for an admin-grant holder; it implements `IAppliesWildcardOption`, so
`PermissionResolutionMiddleware` stores its answer as it is (TASK-823); per-resource grants are not surfaced,
and a type-wide grant whose role or resource type is undeclared is skipped rather than thrown. The admin source
SHALL count a user as admin when they hold the admin grant or the host resolver gives them `"*"` — with
`WildcardPermissionEnabled = false` the host's `"*"` makes nobody an admin, while the admin grant still does
(TASK-823). Both constructors
SHALL refuse a `GrantAwareUserPermissionResolver` as the inner resolver with `ArgumentException`.

#### Scenario: Type-wide grant reaches RequirePermission

- **Given** a user holding type-wide `viewer` (allows `read`) on `presentation`, with resolved permissions wired
- **When** the request's permissions are resolved
- **Then** they contain `"presentation:read"` and the roles contain `"presentation:viewer"`

#### Scenario: Retired role in a type-wide grant

- **Given** a stored type-wide grant whose role the table no longer declares
- **When** the decorator resolves the user's permissions
- **Then** that grant contributes nothing and no exception is thrown, so the user's other endpoints keep working

#### Scenario: Host superadmin is a grant admin

- **Given** a host resolver giving user U `"*"` and no admin grant for U
- **When** `CanAsync(U, …)` is called through `IGrantService`
- **Then** it returns `true`

#### Scenario: Host superadmin is not a grant admin with the wildcard off

- **Given** `WildcardPermissionEnabled = false`, a host resolver giving user U `"*"` and no admin grant for U
- **When** U's permissions are resolved through `GrantAwareUserPermissionResolver` and `UserPermissionResolverAdminSource.IsAdminAsync(U, …)` is called
- **Then** the permissions do not contain `"*"` and `IsAdminAsync` returns `false`

#### Scenario: Admin-grant holder keeps the wildcard with the option off

- **Given** `WildcardPermissionEnabled = false` and user U holding the reserved admin grant in scope
- **When** U's permissions are resolved through `GrantAwareUserPermissionResolver` and stored by the middleware
- **Then** they contain `"*"`, and `IsAdminAsync(U, …)` returns `true`

#### Scenario: Applied twice

- **Given** `AddBirkoGrants(...).WithGrantPermissions()`
- **When** `WithGrantPermissions()` is called again
- **Then** `InvalidOperationException("WithGrantPermissions was already applied.")` is thrown

### Requirement: Owned data is accessible to its owner or to a caller who sees everything, and a denial is 404

The system SHALL decide owner access through `OwnerAccess.CanAccess(caller, owner, seesEverything = false)`
(TASK-541): `true` when `seesEverything`, otherwise only when caller and owner are both present and equal — for
`Guid?` by value, for strings non-empty and ordinal. `OwnedCrudResults` SHALL decide through it: `ReadOwned` answers
404 for an absent or foreign entity and 200 with the DTO otherwise; `CreateClash` answers `null` when there is no
clash, 409 when the clashing id is the caller's and 404 when it is someone else's; `RequireOwned` answers 404 for an
absent or foreign entity and `null` (proceed) with the entity otherwise. For an `ICurrentUser`,
`SeesEverything(viewAllPermission?)` SHALL be true when the permissions contain `"*"` (a host-supplied `"*"` is
absent from the registered `ICurrentUser` implementations' permissions when `WildcardPermissionEnabled` is false) or the given non-empty
view-all permission (throwing `ArgumentNullException` for a null user), and `CanAccess(owner, viewAllPermission?)`
SHALL compare `UserGuid` through `OwnerAccess` for a `Guid?` owner, and for a string owner SHALL match when the user
sees everything or the owner equals, ordinally, either `Subject` or `UserGuid` in its `"D"` form (TASK-1035).

#### Scenario: Two absent identities do not match

- **Given** a caller with no `UserGuid` and an entity with no owner
- **When** `OwnerAccess.CanAccess(null, null)` is evaluated
- **Then** it returns `false`

#### Scenario: A foreign id on create is not revealed

- **Given** a POST carrying an id that already belongs to another owner
- **When** `CreateClash` runs
- **Then** 404 is returned, not 409

#### Scenario: View-all permission

- **Given** a user with permission `orders:view-all` and an order owned by someone else
- **When** `user.CanAccess(order.OwnerGuid, "orders:view-all")` is evaluated
- **Then** it returns `true`

#### Scenario: String owner

- **Given** a user whose `UserGuid` is G and a resource whose owner string is `G.ToString("D")`
- **When** `user.CanAccess(ownerString)` is evaluated
- **Then** it returns `true`; the upper-case or `"N"` form of G does not match

#### Scenario: A subject that is not a Guid owns its data

- **Given** a user whose `Subject` is `"github:4242"` and no `UserGuid`, and a resource whose owner string is `"github:4242"`
- **When** `user.CanAccess(ownerString)` is evaluated
- **Then** it returns `true`

### Requirement: Transport adapters authenticate through the shared static-token service

The system SHALL make `RestAuthenticationService`, `SoapAuthenticationService`, `SseAuthenticationService` and
`WebSocketAuthenticationService` each wrap one `AuthenticationService` over their configuration (a subclass of
`AuthenticationConfiguration`, a null one replaced by defaults), delegate `ValidateToken` and
`IsAuthenticationEnabled` to it, resolve the client IP with `ResolveClientIp` (the WebSocket one not once the
forwarded headers resolved it: TASK-829), and dispose it; each is `IDisposable`
(`SoapAuthenticationService` was not: TASK-709). An `Authorization` header yields a token only under its scheme, through
`AuthenticationService.TokenFromAuthorizationHeader` (scheme matched in any case, value trimmed); a header of another
scheme yields none and extraction goes on to the next source. A raw query string is read through
`AuthenticationService.TokenFromQueryString`: the first pair whose name equals the configured name exactly, split on the
first `=` and URL-unescaped. Each SHALL extract the token as follows:

- REST: the `AuthorizationHeader` (default `Authorization`) bearer token (TASK-709: any other value, such as a `Basic`
  credential, was returned whole as the token); else the `ApiKeyHeader` (default `X-API-Key`); else, when
  `AllowQueryToken` (default true), the `QueryTokenName` (default `token`) query parameter. `RestAuthenticationMiddleware`
  SHALL answer `RestResponse.Unauthorized` when validation fails.
- SOAP: the text of `soap:Header/{SoapHeaderName}/{TokenElementName}` (defaults `Authentication` / `Token`, matched by
  local name), null — logged, never thrown — for unparseable XML; from a query string, the `QueryTokenName` pair.
  `CreateAuthenticationFault`
  builds a `Client` SOAP fault.
- SSE: the `ApiKeyHeader` value; else the `Authorization` token under `AuthorizationHeaderPrefix` (default `Bearer`);
  else, when `AllowQueryToken`, the `QueryTokenName` pair (TASK-709: matched in any case before, and never reached when
  an `Authorization` header of another scheme was present).
- WebSocket: only the `token` query parameter.

#### Scenario: Bearer header on REST

- **Given** a REST request with `Authorization: Bearer abc`
- **When** the token is extracted
- **Then** it is `"abc"`, and the API-key header and query string are not consulted

#### Scenario: Padded token in a SOAP query string

- **Given** the query string `?token=abc%3D%3D`
- **When** `ExtractTokenFromQueryString` is called
- **Then** `"abc=="` is returned

#### Scenario: SSE Authorization header with another scheme (TASK-709)

- **Given** an SSE request with `Authorization: Basic xyz` and `?token=good`
- **When** the connection is authenticated
- **Then** the query token is read and the connection is accepted

#### Scenario: A Basic credential on REST (TASK-709)

- **Given** a REST request with `Authorization: Basic xyz` and `X-API-Key: key`
- **When** the token is extracted
- **Then** it is `"key"`; the Basic credential is never passed to the validator

### Requirement: An SSE connection is allowed without a token only when authentication is switched off

The system SHALL make `SseAuthenticationService.AuthenticateConnection` return `Success` with a fresh client id when
`IsAuthenticationDisabled`; when `IsMisconfigured`, log an error and fail with the same `"Invalid authentication
token"` message an invalid token gets; fail with `"Authentication required: valid token not found"` when no token
was extracted; and otherwise succeed with a fresh client id exactly when `ValidateToken` accepts the token and IP.
Failures carry status 401. `SseAuthenticationMiddleware` SHALL answer `SseResponse.Denied(status, message)` on
failure and otherwise set `context.ClientId` and continue.

#### Scenario: Enabled but nothing configured

- **Given** `Enabled = true` with no tokens or bindings
- **When** an SSE connection arrives with any token
- **Then** it is refused 401 with `"Invalid authentication token"`, indistinguishable from a bad token

#### Scenario: Switched off

- **Given** `Enabled = false`
- **When** an SSE connection arrives without a token
- **Then** it is accepted with a generated client id

### Requirement: A WebSocket endpoint that requires authentication fails closed without the service

The system SHALL make the WebSocket mapping paths, when `requireAuthentication` is true (the default), throw
`InvalidOperationException` at map time when the container reports that `WebSocketAuthenticationService` is not
registered, and SHALL otherwise, per request, answer 401 `"Unauthorized: WebSocket authentication is not configured"`
when the service cannot be resolved, and 401 when `ValidateToken` rejects the query token and client IP (TASK-536).

#### Scenario: Service never registered

- **Given** `MapWebSocketEndpoint("/ws", handler)` with no `WebSocketAuthenticationService` registered
- **When** the endpoint is mapped
- **Then** `InvalidOperationException` is thrown naming the endpoint, instead of accepting anonymous upgrades

#### Scenario: Wrong token

- **Given** a registered service and an upgrade to `/ws?token=wrong`
- **When** the gate runs
- **Then** 401 is written and the handler is not invoked

### Requirement: Behind registered forwarded headers the WebSocket token binding takes their address and refuses a differing list

`WebSocketAuthenticationService.GetClientIpAddress(context)` SHALL return `Connection.RemoteIpAddress` as is when
`HttpContext.Items` holds `TrustedProxySettings.ResolvedItemKey` (set by the `AddBirkoForwardedHeaders` pipeline), so
the client address is decided once and `X-Forwarded-For` or `X-Real-IP` are not walked a second time; without the
marker it SHALL walk the headers through `ResolveClientIp` as before. When `TrustedProxySettings` is registered (the
container then picks the constructor that takes it), the service SHALL throw `InvalidOperationException` at
construction if its own `TrustedProxies` is non-empty and not `SameAs` the host's list, naming both lists; an empty own
list defers to the host's. Its own list is parsed first by `AuthenticationService.ParseTrustedProxies` in its
`TrustedProxyParsing` mode, so a strict list with a bad entry refuses whether or not `TrustedProxySettings` is
registered (TASK-830); the host's list is parsed leniently. A mapping that requires authentication SHALL run the same
checks at map time, reading `IOptions<WebSocketAuthenticationConfiguration>` and, when registered,
`TrustedProxySettings` from the root provider, so either refusal is a startup failure rather than a first-request one
(TASK-829, TASK-830).

#### Scenario: One client address through a trusted proxy

- **Given** `AddBirkoForwardedHeaders` trusting `127.0.0.0/8`, the same WebSocket list, and a request with `X-Forwarded-For: 127.0.0.5` and `X-Real-IP: 1.2.3.4`
- **When** the token binding resolves the client IP
- **Then** it is `127.0.0.5`, the address the middleware produced, not the client-written `1.2.3.4`

#### Scenario: Without the registration

- **Given** no `AddBirkoForwardedHeaders` and a WebSocket list `["127.0.0.1"]`
- **When** a loopback request sends `X-Forwarded-For: 203.0.113.7`
- **Then** the connection reads `127.0.0.1` and the token binding `203.0.113.7`, as before

#### Scenario: A differing list

- **Given** a host list `["10.0.0.5"]` and a WebSocket list `["10.0.0.6"]`, or a host list that is empty and a non-empty WebSocket list
- **When** the service is constructed or the endpoint is mapped
- **Then** `InvalidOperationException` is thrown; an empty WebSocket list or the same list is accepted

#### Scenario: A bad entry without the registration (TASK-830)

- **Given** no `AddBirkoForwardedHeaders` and a WebSocket list `["10.0.0.300"]` under the default strict parsing
- **When** an endpoint requiring authentication is mapped and the host starts
- **Then** `InvalidOperationException` is thrown beginning `WebSocketAuthenticationConfiguration.TrustedProxies: ` and quoting `'10.0.0.300'`; before, the list read as empty and the host started
