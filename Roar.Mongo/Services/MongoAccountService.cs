using System.Net.Mail;
using System.Security.Cryptography;
using System.Text;
using MongoDB.Driver;

namespace Roar.Mongo;

public sealed class MongoAccountService(IMongoDatabase database, IPasswordHashService passwords) : IAccountService
{
	private readonly IMongoCollection<MongoDinerAccount> accounts = database.GetCollection<MongoDinerAccount>("dinerAccounts");
	private readonly IMongoCollection<MongoEmailVerification> verifications = database.GetCollection<MongoEmailVerification>("emailVerifications");

	public async Task<ServiceResult<AccountRegistration>> RegisterAsync(RegisterAccountCommand command, CancellationToken cancellationToken)
	{
		var name = command.Name?.Trim();
		var email = NormalizeEmail(command.Email);
		if (name is not { Length: >= 1 and <= 80 } || email is null || command.Password is not { Length: >= 10 and <= 128 })
			return ServiceResult<AccountRegistration>.Fail(ServiceError.Invalid, "Enter your name, a valid email address and a password of at least 10 characters.");

		await EnsureIndexesAsync(cancellationToken);
		var account = new MongoDinerAccount
		{
			Id = Guid.NewGuid().ToString("N"),
			Name = name,
			Email = email,
			NormalizedEmail = email.ToUpperInvariant(),
			PasswordHash = passwords.Hash(command.Password),
			CreatedAt = DateTimeOffset.UtcNow
		};
		try
		{
			await accounts.InsertOneAsync(account, cancellationToken: cancellationToken);
		}
		catch (MongoWriteException error) when (error.WriteError.Category == ServerErrorCategory.DuplicateKey)
		{
			return ServiceResult<AccountRegistration>.Fail(ServiceError.Conflict, "An account already exists for that email address.");
		}

		var token = await CreateTokenAsync(account.Id, cancellationToken);
		return ServiceResult<AccountRegistration>.Ok(new AccountRegistration(account.ToDomain(), token));
	}

	public async Task<ServiceResult<AccountVerification>> VerifyEmailAsync(string token, CancellationToken cancellationToken)
	{
		if (string.IsNullOrWhiteSpace(token))
			return ServiceResult<AccountVerification>.Fail(ServiceError.Invalid, "The verification link is invalid or expired.");
		var tokenHash = HashToken(token);
		var verification = await verifications.Find(item => item.TokenHash == tokenHash && item.UsedAt == null && item.ExpiresAt > DateTimeOffset.UtcNow).FirstOrDefaultAsync(cancellationToken);
		if (verification is null)
			return ServiceResult<AccountVerification>.Fail(ServiceError.Invalid, "The verification link is invalid or expired.");
		var account = await accounts.Find(item => item.Id == verification.AccountId).FirstOrDefaultAsync(cancellationToken);
		if (account is null)
			return ServiceResult<AccountVerification>.Fail(ServiceError.NotFound, "Account not found.");

		var alreadyVerified = account.EmailVerified;
		var now = DateTimeOffset.UtcNow;
		if (!alreadyVerified)
		{
			account.EmailVerified = true;
			account.EmailVerifiedAt = now;
			await accounts.ReplaceOneAsync(item => item.Id == account.Id, account, cancellationToken: cancellationToken);
		}
		verification.UsedAt = now;
		await verifications.ReplaceOneAsync(item => item.Id == verification.Id, verification, cancellationToken: cancellationToken);
		return ServiceResult<AccountVerification>.Ok(new AccountVerification(account.ToDomain(), alreadyVerified));
	}

	public async Task<ServiceResult<AccountRegistration>> CreateVerificationAsync(string email, CancellationToken cancellationToken)
	{
		var normalized = NormalizeEmail(email)?.ToUpperInvariant();
		if (normalized is null)
			return ServiceResult<AccountRegistration>.Fail(ServiceError.Invalid, "Enter a valid email address.");
		var account = await accounts.Find(item => item.NormalizedEmail == normalized).FirstOrDefaultAsync(cancellationToken);
		if (account is null)
			return ServiceResult<AccountRegistration>.Fail(ServiceError.NotFound, "Account not found.");
		if (account.EmailVerified)
			return ServiceResult<AccountRegistration>.Fail(ServiceError.Conflict, "That email address is already verified.");
		var token = await CreateTokenAsync(account.Id, cancellationToken);
		return ServiceResult<AccountRegistration>.Ok(new AccountRegistration(account.ToDomain(), token));
	}

	public async Task<ServiceResult<DinerAccount>> ValidateCredentialsAsync(string email, string password, CancellationToken cancellationToken)
	{
		var normalized = NormalizeEmail(email)?.ToUpperInvariant();
		var account = normalized is null ? null : await accounts.Find(item => item.NormalizedEmail == normalized).FirstOrDefaultAsync(cancellationToken);
		if (account is null || !passwords.Verify(account.PasswordHash, password))
			return ServiceResult<DinerAccount>.Fail(ServiceError.Unauthorized, "Email or password is incorrect.");
		if (!account.EmailVerified)
			return ServiceResult<DinerAccount>.Fail(ServiceError.Conflict, "Verify your email before signing in.");
		return ServiceResult<DinerAccount>.Ok(account.ToDomain());
	}

	public async Task<DinerAccount?> GetAsync(string accountId, CancellationToken cancellationToken) =>
		(await accounts.Find(item => item.Id == accountId).FirstOrDefaultAsync(cancellationToken))?.ToDomain();

	private async Task<string> CreateTokenAsync(string accountId, CancellationToken cancellationToken)
	{
		var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');
		await verifications.InsertOneAsync(new MongoEmailVerification
		{
			Id = Guid.NewGuid().ToString("N"),
			AccountId = accountId,
			TokenHash = HashToken(token),
			ExpiresAt = DateTimeOffset.UtcNow.AddHours(24)
		}, cancellationToken: cancellationToken);
		return token;
	}

	private async Task EnsureIndexesAsync(CancellationToken cancellationToken)
	{
		await accounts.Indexes.CreateOneAsync(new CreateIndexModel<MongoDinerAccount>(
			Builders<MongoDinerAccount>.IndexKeys.Ascending(item => item.NormalizedEmail),
			new CreateIndexOptions { Unique = true, Name = "ux_diner_accounts_email" }), cancellationToken: cancellationToken);
		await verifications.Indexes.CreateOneAsync(new CreateIndexModel<MongoEmailVerification>(
			Builders<MongoEmailVerification>.IndexKeys.Ascending(item => item.TokenHash),
			new CreateIndexOptions { Unique = true, Name = "ux_email_verifications_token" }), cancellationToken: cancellationToken);
		await verifications.Indexes.CreateOneAsync(new CreateIndexModel<MongoEmailVerification>(
			Builders<MongoEmailVerification>.IndexKeys.Ascending(item => item.ExpiresAt),
			new CreateIndexOptions { ExpireAfter = TimeSpan.Zero, Name = "ttl_email_verifications_expiry" }), cancellationToken: cancellationToken);
	}

	private static string? NormalizeEmail(string? value)
	{
		var candidate = value?.Trim();
		return MailAddress.TryCreate(candidate, out var parsed) && string.Equals(parsed.Address, candidate, StringComparison.OrdinalIgnoreCase)
			? parsed.Address.ToLowerInvariant()
			: null;
	}

	private static string HashToken(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
