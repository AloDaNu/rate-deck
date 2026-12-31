using MediaReviewsPortal.Data;
using MediaReviewsPortal.Models;
using Npgsql;

namespace MediaReviewsPortal.Repositories;

public interface IUserRepository
{
    Task<User?> GetByIdAsync(Guid id);
    Task<User?> GetByLoginAsync(string loginOrEmail);
    Task<bool> ExistsAsync(string username, string email);
    Task<User> CreateAsync(User user);
    Task<IReadOnlyList<User>> GetAllAsync();
    Task<bool> UpdateRoleAsync(Guid userId, string role);
    Task<bool> ToggleActiveAsync(Guid userId);
    Task<bool> UpdateProfileAsync(Guid userId, string displayName, string bio, string avatarColor);
    Task<bool> UpdatePasswordAsync(Guid userId, string passwordHash);
}

public class UserRepository : IUserRepository
{
    private readonly IDbConnectionFactory _dbFactory;

    public UserRepository(IDbConnectionFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<User?> GetByIdAsync(Guid id)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = @"
            SELECT id, username, display_name, email, password_hash, role, avatar_color, bio, is_active, created_at
            FROM users WHERE id = @id;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);

        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapUser(reader) : null;
    }

    public async Task<User?> GetByLoginAsync(string loginOrEmail)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = @"
            SELECT id, username, display_name, email, password_hash, role, avatar_color, bio, is_active, created_at
            FROM users
            WHERE LOWER(username) = LOWER(@login) OR LOWER(email) = LOWER(@login)
            LIMIT 1;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("login", loginOrEmail.Trim());

        await using var reader = await cmd.ExecuteReaderAsync();
        return await reader.ReadAsync() ? MapUser(reader) : null;
    }

    public async Task<bool> ExistsAsync(string username, string email)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = @"
            SELECT COUNT(*) FROM users
            WHERE LOWER(username) = LOWER(@username) OR LOWER(email) = LOWER(@email);";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("username", username.Trim());
        cmd.Parameters.AddWithValue("email", email.Trim());

        return Convert.ToInt64(await cmd.ExecuteScalarAsync()) > 0;
    }

    public async Task<User> CreateAsync(User user)
    {
        if (user.Id == Guid.Empty) user.Id = Guid.NewGuid();
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();

        const string sql = @"
            INSERT INTO users (id, username, display_name, email, password_hash, role, avatar_color, bio, is_active)
            VALUES (@id, @username, @displayName, @email, @passwordHash, @role, @color, @bio, @isActive)
            RETURNING created_at;";

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", user.Id);
        cmd.Parameters.AddWithValue("username", user.Username.Trim());
        cmd.Parameters.AddWithValue("displayName", user.DisplayName.Trim());
        cmd.Parameters.AddWithValue("email", user.Email.Trim());
        cmd.Parameters.AddWithValue("passwordHash", user.PasswordHash);
        cmd.Parameters.AddWithValue("role", user.Role);
        cmd.Parameters.AddWithValue("color", user.AvatarColor);
        cmd.Parameters.AddWithValue("bio", user.Bio ?? "");
        cmd.Parameters.AddWithValue("isActive", user.IsActive);

        var createdAt = await cmd.ExecuteScalarAsync();
        if (createdAt is DateTime dt) user.CreatedAt = dt;
        return user;
    }

    public async Task<IReadOnlyList<User>> GetAllAsync()
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = @"
            SELECT id, username, display_name, email, password_hash, role, avatar_color, bio, is_active, created_at
            FROM users
            ORDER BY created_at DESC;";
        await using var cmd = new NpgsqlCommand(sql, conn);

        var list = new List<User>();
        await using var reader = await cmd.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            list.Add(MapUser(reader));
        }
        return list;
    }

    public async Task<bool> UpdateRoleAsync(Guid userId, string role)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = "UPDATE users SET role = @role WHERE id = @id;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("role", role);
        cmd.Parameters.AddWithValue("id", userId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> ToggleActiveAsync(Guid userId)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = "UPDATE users SET is_active = NOT is_active WHERE id = @id;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", userId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> UpdateProfileAsync(Guid userId, string displayName, string bio, string avatarColor)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = @"
            UPDATE users
            SET display_name = @displayName, bio = @bio, avatar_color = @color
            WHERE id = @id;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("displayName", displayName.Trim());
        cmd.Parameters.AddWithValue("bio", bio.Trim());
        cmd.Parameters.AddWithValue("color", avatarColor);
        cmd.Parameters.AddWithValue("id", userId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> UpdatePasswordAsync(Guid userId, string passwordHash)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = "UPDATE users SET password_hash = @passwordHash WHERE id = @id;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("passwordHash", passwordHash);
        cmd.Parameters.AddWithValue("id", userId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    private static User MapUser(NpgsqlDataReader r) => new()
    {
        Id = r.GetGuid(0),
        Username = r.GetString(1),
        DisplayName = r.GetString(2),
        Email = r.GetString(3),
        PasswordHash = r.GetString(4),
        Role = r.GetString(5),
        AvatarColor = r.GetString(6),
        Bio = r.GetString(7),
        IsActive = r.GetBoolean(8),
        CreatedAt = r.GetDateTime(9)
    };
}
