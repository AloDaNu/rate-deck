using MediaReviewsPortal.Data;
using MediaReviewsPortal.Models;
using Npgsql;

namespace MediaReviewsPortal.Repositories;

public interface IGroupRepository
{
    Task<List<FriendGroup>> GetUserGroupsAsync(Guid userId);
    Task<Guid> CreateGroupAsync(string name, string description, Guid ownerId);
    Task<(bool Success, string Message, Guid? GroupId)> JoinByInviteCodeAsync(string inviteCode, Guid userId);
    Task<(bool Success, string Message)> AddMemberByUsernameAsync(Guid groupId, string username, Guid actorUserId);
    Task<bool> RemoveMemberAsync(Guid groupId, Guid targetUserId, Guid actorUserId);
    Task<bool> UpdateGroupAsync(Guid groupId, string name, string description, Guid actorUserId);
    Task<bool> DeleteGroupAsync(Guid groupId, Guid actorUserId);
    Task<GroupDetailsViewModel?> GetGroupDetailsAsync(Guid groupId, Guid currentUserId, Guid? selectedFolderId = null);

    Task<Guid?> CreateFolderAsync(Guid groupId, string name, string description, string icon, string color, Guid userId);
    Task<bool> DeleteFolderAsync(Guid folderId, Guid groupId, Guid userId);
    Task<bool> AddItemToFolderAsync(Guid folderId, Guid mediaItemId, Guid userId, string? note);
    Task<bool> RemoveItemFromFolderAsync(Guid folderId, Guid mediaItemId, Guid userId);

    Task<List<GroupFolderOption>> GetUserFolderOptionsAsync(Guid userId);
    Task<List<GroupReviewFeedItem>> GetFriendsActivityFeedAsync(Guid userId, int limit = 8);
    Task<WheelItem?> GetRandomFromFolderAsync(Guid folderId, Guid userId);
}

public class GroupRepository : IGroupRepository
{
    private readonly IDbConnectionFactory _dbFactory;

    public GroupRepository(IDbConnectionFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public async Task<List<FriendGroup>> GetUserGroupsAsync(Guid userId)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = @"
            SELECT fg.id, fg.name, fg.description, fg.invite_code, fg.owner_id, u.display_name, fg.created_at,
                   (SELECT COUNT(*) FROM group_members gm2 WHERE gm2.group_id = fg.id) AS members_cnt,
                   (SELECT COUNT(*) FROM group_folders gf WHERE gf.group_id = fg.id) AS folders_cnt
            FROM friend_groups fg
            JOIN group_members gm ON gm.group_id = fg.id
            JOIN users u ON u.id = fg.owner_id
            WHERE gm.user_id = @uid
            ORDER BY fg.created_at DESC;";

        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("uid", userId);

        var list = new List<FriendGroup>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new FriendGroup
            {
                Id = r.GetGuid(0),
                Name = r.GetString(1),
                Description = r.GetString(2),
                InviteCode = r.GetString(3),
                OwnerId = r.GetGuid(4),
                OwnerDisplayName = r.GetString(5),
                CreatedAt = r.GetDateTime(6),
                MembersCount = Convert.ToInt32(r.GetInt64(7)),
                FoldersCount = Convert.ToInt32(r.GetInt64(8))
            });
        }
        return list;
    }

    public async Task<Guid> CreateGroupAsync(string name, string description, Guid ownerId)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        await using var tx = await conn.BeginTransactionAsync();

        try
        {
            var groupId = Guid.NewGuid();
            var inviteCode = GenerateInviteCode();

            const string insertGroup = @"
                INSERT INTO friend_groups (id, name, description, invite_code, owner_id)
                VALUES (@id, @name, @desc, @code, @ownerId);";
            await using (var cmd = new NpgsqlCommand(insertGroup, conn, tx))
            {
                cmd.Parameters.AddWithValue("id", groupId);
                cmd.Parameters.AddWithValue("name", name.Trim());
                cmd.Parameters.AddWithValue("desc", description?.Trim() ?? "");
                cmd.Parameters.AddWithValue("code", inviteCode);
                cmd.Parameters.AddWithValue("ownerId", ownerId);
                await cmd.ExecuteNonQueryAsync();
            }

            const string insertOwner = @"
                INSERT INTO group_members (group_id, user_id, member_role)
                VALUES (@gid, @uid, 'Owner');";
            await using (var cmd = new NpgsqlCommand(insertOwner, conn, tx))
            {
                cmd.Parameters.AddWithValue("gid", groupId);
                cmd.Parameters.AddWithValue("uid", ownerId);
                await cmd.ExecuteNonQueryAsync();
            }

            const string insertDefaultFolder = @"
                INSERT INTO group_folders (id, group_id, name, description, icon, color, created_by)
                VALUES (@fid, @gid, @fname, @fdesc, @icon, @color, @uid);";
            await using (var cmd = new NpgsqlCommand(insertDefaultFolder, conn, tx))
            {
                cmd.Parameters.AddWithValue("fid", Guid.NewGuid());
                cmd.Parameters.AddWithValue("gid", groupId);
                cmd.Parameters.AddWithValue("fname", "Посмотреть / поиграть вместе");
                cmd.Parameters.AddWithValue("fdesc", "Общий список кандидатов для совместного отдыха.");
                cmd.Parameters.AddWithValue("icon", "EVE");
                cmd.Parameters.AddWithValue("color", "#e8a838");
                cmd.Parameters.AddWithValue("uid", ownerId);
                await cmd.ExecuteNonQueryAsync();
            }

            await tx.CommitAsync();
            return groupId;
        }
        catch
        {
            await tx.RollbackAsync();
            throw;
        }
    }

    public async Task<(bool Success, string Message, Guid? GroupId)> JoinByInviteCodeAsync(string inviteCode, Guid userId)
    {
        if (string.IsNullOrWhiteSpace(inviteCode))
            return (false, "Введите инвайт-код группы.", null);

        await using var conn = await _dbFactory.CreateOpenConnectionAsync();

        const string findSql = "SELECT id, name FROM friend_groups WHERE UPPER(invite_code) = UPPER(@code);";
        Guid? groupId = null;
        string groupName = "";
        await using (var cmd = new NpgsqlCommand(findSql, conn))
        {
            cmd.Parameters.AddWithValue("code", inviteCode.Trim());
            await using var r = await cmd.ExecuteReaderAsync();
            if (await r.ReadAsync())
            {
                groupId = r.GetGuid(0);
                groupName = r.GetString(1);
            }
        }

        if (!groupId.HasValue)
            return (false, "Группа с таким инвайт-кодом не найдена.", null);

        const string insertSql = @"
            INSERT INTO group_members (group_id, user_id, member_role)
            VALUES (@gid, @uid, 'Member')
            ON CONFLICT (group_id, user_id) DO NOTHING;";
        await using (var cmd = new NpgsqlCommand(insertSql, conn))
        {
            cmd.Parameters.AddWithValue("gid", groupId.Value);
            cmd.Parameters.AddWithValue("uid", userId);
            var rows = await cmd.ExecuteNonQueryAsync();
            if (rows == 0)
                return (true, $"Вы уже состоите в группе «{groupName}».", groupId);
        }

        return (true, $"Вы успешно присоединились к группе «{groupName}»!", groupId);
    }

    public async Task<(bool Success, string Message)> AddMemberByUsernameAsync(Guid groupId, string username, Guid actorUserId)
    {
        if (string.IsNullOrWhiteSpace(username))
            return (false, "Укажите логин друга.");

        await using var conn = await _dbFactory.CreateOpenConnectionAsync();

        if (!await IsMemberAsync(conn, groupId, actorUserId))
            return (false, "У вас нет доступа к этой группе.");

        const string findUser = "SELECT id, display_name FROM users WHERE LOWER(username) = LOWER(@uname) AND is_active = TRUE;";
        Guid? friendId = null;
        string friendName = "";
        await using (var cmd = new NpgsqlCommand(findUser, conn))
        {
            cmd.Parameters.AddWithValue("uname", username.Trim());
            await using var r = await cmd.ExecuteReaderAsync();
            if (await r.ReadAsync())
            {
                friendId = r.GetGuid(0);
                friendName = r.GetString(1);
            }
        }

        if (!friendId.HasValue)
            return (false, $"Пользователь «{username.Trim()}» не найден.");

        const string insertSql = @"
            INSERT INTO group_members (group_id, user_id, member_role)
            VALUES (@gid, @uid, 'Member')
            ON CONFLICT (group_id, user_id) DO NOTHING;";
        await using (var cmd = new NpgsqlCommand(insertSql, conn))
        {
            cmd.Parameters.AddWithValue("gid", groupId);
            cmd.Parameters.AddWithValue("uid", friendId.Value);
            var rows = await cmd.ExecuteNonQueryAsync();
            if (rows == 0)
                return (false, $"{friendName} уже состоит в этой группе.");
        }

        return (true, $"Друг {friendName} добавлен в группу! Теперь вы видите оценки друг друга.");
    }

    public async Task<bool> RemoveMemberAsync(Guid groupId, Guid targetUserId, Guid actorUserId)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string ownerCheck = "SELECT owner_id FROM friend_groups WHERE id = @gid;";
        await using var checkCmd = new NpgsqlCommand(ownerCheck, conn);
        checkCmd.Parameters.AddWithValue("gid", groupId);
        var ownerObj = await checkCmd.ExecuteScalarAsync();
        if (ownerObj is not Guid ownerId) return false;

        if (actorUserId != ownerId && actorUserId != targetUserId) return false;
        if (targetUserId == ownerId) return false;

        const string delSql = "DELETE FROM group_members WHERE group_id = @gid AND user_id = @uid;";
        await using var delCmd = new NpgsqlCommand(delSql, conn);
        delCmd.Parameters.AddWithValue("gid", groupId);
        delCmd.Parameters.AddWithValue("uid", targetUserId);
        return await delCmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> UpdateGroupAsync(Guid groupId, string name, string description, Guid actorUserId)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = @"
            UPDATE friend_groups
            SET name = @name, description = @desc
            WHERE id = @gid AND owner_id = @uid;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("gid", groupId);
        cmd.Parameters.AddWithValue("name", name.Trim());
        cmd.Parameters.AddWithValue("desc", description?.Trim() ?? "");
        cmd.Parameters.AddWithValue("uid", actorUserId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> DeleteGroupAsync(Guid groupId, Guid actorUserId)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = "DELETE FROM friend_groups WHERE id = @gid AND owner_id = @uid;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("gid", groupId);
        cmd.Parameters.AddWithValue("uid", actorUserId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<GroupDetailsViewModel?> GetGroupDetailsAsync(Guid groupId, Guid currentUserId, Guid? selectedFolderId = null)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();

        const string roleSql = "SELECT member_role FROM group_members WHERE group_id = @gid AND user_id = @uid;";
        string? currentRole = null;
        await using (var cmd = new NpgsqlCommand(roleSql, conn))
        {
            cmd.Parameters.AddWithValue("gid", groupId);
            cmd.Parameters.AddWithValue("uid", currentUserId);
            currentRole = (await cmd.ExecuteScalarAsync()) as string;
        }
        if (currentRole == null) return null;

        const string groupSql = @"
            SELECT fg.id, fg.name, fg.description, fg.invite_code, fg.owner_id, u.display_name, fg.created_at
            FROM friend_groups fg
            JOIN users u ON u.id = fg.owner_id
            WHERE fg.id = @gid;";
        FriendGroup? group = null;
        await using (var cmd = new NpgsqlCommand(groupSql, conn))
        {
            cmd.Parameters.AddWithValue("gid", groupId);
            await using var r = await cmd.ExecuteReaderAsync();
            if (await r.ReadAsync())
            {
                group = new FriendGroup
                {
                    Id = r.GetGuid(0),
                    Name = r.GetString(1),
                    Description = r.GetString(2),
                    InviteCode = r.GetString(3),
                    OwnerId = r.GetGuid(4),
                    OwnerDisplayName = r.GetString(5),
                    CreatedAt = r.GetDateTime(6)
                };
            }
        }
        if (group == null) return null;

        const string membersSql = @"
            SELECT u.id, u.username, u.display_name, u.avatar_color, gm.member_role, gm.joined_at,
                   COUNT(r.id) FILTER (WHERE r.visibility IN ('Public', 'Groups') OR r.user_id = @uid) AS rev_cnt,
                   COALESCE(ROUND(AVG(r.rating) FILTER (WHERE r.visibility IN ('Public', 'Groups') OR r.user_id = @uid)::numeric, 1), 0) AS avg_rating
            FROM group_members gm
            JOIN users u ON u.id = gm.user_id
            LEFT JOIN reviews r ON r.user_id = u.id
            WHERE gm.group_id = @gid
            GROUP BY u.id, u.username, u.display_name, u.avatar_color, gm.member_role, gm.joined_at
            ORDER BY CASE gm.member_role WHEN 'Owner' THEN 0 WHEN 'Moderator' THEN 1 ELSE 2 END, gm.joined_at ASC;";
        var members = new List<GroupMemberView>();
        await using (var cmd = new NpgsqlCommand(membersSql, conn))
        {
            cmd.Parameters.AddWithValue("gid", groupId);
            cmd.Parameters.AddWithValue("uid", currentUserId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                members.Add(new GroupMemberView
                {
                    UserId = r.GetGuid(0),
                    Username = r.GetString(1),
                    DisplayName = r.GetString(2),
                    AvatarColor = r.GetString(3),
                    MemberRole = r.GetString(4),
                    JoinedAt = r.GetDateTime(5),
                    ReviewsCount = Convert.ToInt32(r.GetInt64(6)),
                    AverageRating = Convert.ToDouble(r.GetDecimal(7))
                });
            }
        }

        const string foldersSql = @"
            SELECT gf.id, gf.group_id, gf.name, gf.description, gf.icon, gf.color,
                   COALESCE(u.display_name, 'Система'), gf.created_at
            FROM group_folders gf
            LEFT JOIN users u ON u.id = gf.created_by
            WHERE gf.group_id = @gid
            ORDER BY gf.created_at ASC;";
        var folders = new List<GroupFolderView>();
        await using (var cmd = new NpgsqlCommand(foldersSql, conn))
        {
            cmd.Parameters.AddWithValue("gid", groupId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                folders.Add(new GroupFolderView
                {
                    Id = r.GetGuid(0),
                    GroupId = r.GetGuid(1),
                    Name = r.GetString(2),
                    Description = r.GetString(3),
                    Icon = r.GetString(4),
                    Color = r.GetString(5),
                    CreatedByName = r.GetString(6),
                    CreatedAt = r.GetDateTime(7)
                });
            }
        }

        const string folderItemsSql = @"
            SELECT fi.folder_id, m.id, m.title, m.media_type, m.poster_url,
                   COALESCE(ARRAY(
                       SELECT g.name FROM media_genres mg
                       JOIN genres g ON g.id = mg.genre_id
                       WHERE mg.media_item_id = m.id
                       ORDER BY g.name
                   ), ARRAY[]::TEXT[]) AS genres,
                   COALESCE((
                       SELECT ROUND(AVG(r.rating)::numeric, 1)
                       FROM reviews r
                       JOIN group_members gm ON gm.user_id = r.user_id AND gm.group_id = @gid
                       WHERE r.media_item_id = m.id
                   ), 0) AS grp_avg,
                   COALESCE(u.display_name, 'Участник'), fi.note, fi.added_at
            FROM folder_items fi
            JOIN group_folders gf ON gf.id = fi.folder_id
            JOIN media_items m ON m.id = fi.media_item_id
            LEFT JOIN users u ON u.id = fi.added_by
            WHERE gf.group_id = @gid
            ORDER BY fi.added_at DESC;";
        var folderMap = folders.ToDictionary(f => f.Id);
        await using (var cmd = new NpgsqlCommand(folderItemsSql, conn))
        {
            cmd.Parameters.AddWithValue("gid", groupId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                var fId = r.GetGuid(0);
                if (folderMap.TryGetValue(fId, out var folder))
                {
                    folder.Items.Add(new FolderItemView
                    {
                        FolderId = fId,
                        MediaItemId = r.GetGuid(1),
                        Title = r.GetString(2),
                        MediaType = r.GetString(3),
                        PosterUrl = r.IsDBNull(4) ? null : r.GetString(4),
                        Genres = r.GetFieldValue<string[]>(5).ToList(),
                        GroupAverageRating = Convert.ToDouble(r.GetDecimal(6)),
                        AddedByName = r.GetString(7),
                        Note = r.GetString(8),
                        AddedAt = r.GetDateTime(9)
                    });
                }
            }
        }

        const string feedSql = @"
            SELECT r.id, m.id, m.title, m.media_type, m.poster_url,
                   u.id, u.username, u.display_name, u.avatar_color,
                   r.rating, r.review_text, r.visibility, r.updated_at
            FROM reviews r
            JOIN group_members gm ON gm.user_id = r.user_id AND gm.group_id = @gid
            JOIN users u ON u.id = r.user_id
            JOIN media_items m ON m.id = r.media_item_id
            WHERE r.visibility IN ('Public', 'Groups') OR r.user_id = @uid
            ORDER BY r.updated_at DESC
            LIMIT 40;";
        var feed = new List<GroupReviewFeedItem>();
        await using (var cmd = new NpgsqlCommand(feedSql, conn))
        {
            cmd.Parameters.AddWithValue("gid", groupId);
            cmd.Parameters.AddWithValue("uid", currentUserId);
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                feed.Add(new GroupReviewFeedItem
                {
                    ReviewId = r.GetGuid(0),
                    MediaItemId = r.GetGuid(1),
                    MediaTitle = r.GetString(2),
                    MediaType = r.GetString(3),
                    PosterUrl = r.IsDBNull(4) ? null : r.GetString(4),
                    AuthorId = r.GetGuid(5),
                    AuthorUsername = r.GetString(6),
                    AuthorDisplayName = r.GetString(7),
                    AuthorAvatarColor = r.GetString(8),
                    Rating = r.GetInt32(9),
                    ReviewText = r.GetString(10),
                    Visibility = r.GetString(11),
                    UpdatedAt = r.GetDateTime(12)
                });
            }
        }

        const string allTitlesSql = @"
            SELECT id, title, media_type FROM media_items ORDER BY title ASC LIMIT 150;";
        var catalogTitles = new List<MediaCardViewModel>();
        await using (var cmd = new NpgsqlCommand(allTitlesSql, conn))
        {
            await using var r = await cmd.ExecuteReaderAsync();
            while (await r.ReadAsync())
            {
                catalogTitles.Add(new MediaCardViewModel
                {
                    Id = r.GetGuid(0),
                    Title = r.GetString(1),
                    MediaType = r.GetString(2)
                });
            }
        }

        group.MembersCount = members.Count;
        group.FoldersCount = folders.Count;

        return new GroupDetailsViewModel
        {
            Group = group,
            CurrentUserRole = currentRole,
            CurrentUserId = currentUserId,
            Members = members,
            Folders = folders,
            SelectedFolderId = selectedFolderId ?? folders.FirstOrDefault()?.Id,
            ReviewsFeed = feed,
            AllCatalogTitles = catalogTitles
        };
    }

    public async Task<Guid?> CreateFolderAsync(Guid groupId, string name, string description, string icon, string color, Guid userId)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        if (!await IsMemberAsync(conn, groupId, userId)) return null;

        var id = Guid.NewGuid();
        const string sql = @"
            INSERT INTO group_folders (id, group_id, name, description, icon, color, created_by)
            VALUES (@id, @gid, @name, @desc, @icon, @color, @uid);";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("id", id);
        cmd.Parameters.AddWithValue("gid", groupId);
        cmd.Parameters.AddWithValue("name", name.Trim());
        cmd.Parameters.AddWithValue("desc", description?.Trim() ?? "");
        cmd.Parameters.AddWithValue("icon", string.IsNullOrWhiteSpace(icon) ? "DIR" : icon.Trim());
        cmd.Parameters.AddWithValue("color", string.IsNullOrWhiteSpace(color) ? "#e8a838" : color.Trim());
        cmd.Parameters.AddWithValue("uid", userId);
        await cmd.ExecuteNonQueryAsync();
        return id;
    }

    public async Task<bool> DeleteFolderAsync(Guid folderId, Guid groupId, Guid userId)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        if (!await IsMemberAsync(conn, groupId, userId)) return false;

        const string sql = "DELETE FROM group_folders WHERE id = @fid AND group_id = @gid;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("fid", folderId);
        cmd.Parameters.AddWithValue("gid", groupId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> AddItemToFolderAsync(Guid folderId, Guid mediaItemId, Guid userId, string? note)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string checkSql = @"
            SELECT COUNT(*)
            FROM group_folders gf
            JOIN group_members gm ON gm.group_id = gf.group_id
            WHERE gf.id = @fid AND gm.user_id = @uid;";
        await using (var checkCmd = new NpgsqlCommand(checkSql, conn))
        {
            checkCmd.Parameters.AddWithValue("fid", folderId);
            checkCmd.Parameters.AddWithValue("uid", userId);
            if (Convert.ToInt64(await checkCmd.ExecuteScalarAsync()) == 0) return false;
        }

        const string sql = @"
            INSERT INTO folder_items (folder_id, media_item_id, added_by, note)
            VALUES (@fid, @mid, @uid, @note)
            ON CONFLICT (folder_id, media_item_id) DO UPDATE SET note = EXCLUDED.note;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("fid", folderId);
        cmd.Parameters.AddWithValue("mid", mediaItemId);
        cmd.Parameters.AddWithValue("uid", userId);
        cmd.Parameters.AddWithValue("note", note?.Trim() ?? "");
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<bool> RemoveItemFromFolderAsync(Guid folderId, Guid mediaItemId, Guid userId)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = @"
            DELETE FROM folder_items fi
            USING group_folders gf, group_members gm
            WHERE fi.folder_id = gf.id
              AND gm.group_id = gf.group_id
              AND fi.folder_id = @fid
              AND fi.media_item_id = @mid
              AND gm.user_id = @uid;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("fid", folderId);
        cmd.Parameters.AddWithValue("mid", mediaItemId);
        cmd.Parameters.AddWithValue("uid", userId);
        return await cmd.ExecuteNonQueryAsync() > 0;
    }

    public async Task<List<GroupFolderOption>> GetUserFolderOptionsAsync(Guid userId)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = @"
            SELECT gf.id, gf.group_id, fg.name, gf.name, gf.icon
            FROM group_folders gf
            JOIN friend_groups fg ON fg.id = gf.group_id
            JOIN group_members gm ON gm.group_id = fg.id
            WHERE gm.user_id = @uid
            ORDER BY fg.name, gf.name;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("uid", userId);

        var list = new List<GroupFolderOption>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new GroupFolderOption
            {
                FolderId = r.GetGuid(0),
                GroupId = r.GetGuid(1),
                GroupName = r.GetString(2),
                FolderName = r.GetString(3),
                FolderIcon = r.GetString(4)
            });
        }
        return list;
    }

    public async Task<List<GroupReviewFeedItem>> GetFriendsActivityFeedAsync(Guid userId, int limit = 8)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = @"
            SELECT DISTINCT ON (r.id)
                   r.id, m.id, m.title, m.media_type, m.poster_url,
                   u.id, u.username, u.display_name, u.avatar_color,
                   r.rating, r.review_text, r.visibility, r.updated_at
            FROM reviews r
            JOIN users u ON u.id = r.user_id
            JOIN media_items m ON m.id = r.media_item_id
            JOIN group_members gm1 ON gm1.user_id = r.user_id
            JOIN group_members gm2 ON gm2.group_id = gm1.group_id AND gm2.user_id = @uid
            WHERE r.visibility IN ('Public', 'Groups')
            ORDER BY r.id, r.updated_at DESC;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("uid", userId);

        var list = new List<GroupReviewFeedItem>();
        await using var r = await cmd.ExecuteReaderAsync();
        while (await r.ReadAsync())
        {
            list.Add(new GroupReviewFeedItem
            {
                ReviewId = r.GetGuid(0),
                MediaItemId = r.GetGuid(1),
                MediaTitle = r.GetString(2),
                MediaType = r.GetString(3),
                PosterUrl = r.IsDBNull(4) ? null : r.GetString(4),
                AuthorId = r.GetGuid(5),
                AuthorUsername = r.GetString(6),
                AuthorDisplayName = r.GetString(7),
                AuthorAvatarColor = r.GetString(8),
                Rating = r.GetInt32(9),
                ReviewText = r.GetString(10),
                Visibility = r.GetString(11),
                UpdatedAt = r.GetDateTime(12)
            });
        }
        return list.OrderByDescending(x => x.UpdatedAt).Take(limit).ToList();
    }

    public async Task<WheelItem?> GetRandomFromFolderAsync(Guid folderId, Guid userId)
    {
        await using var conn = await _dbFactory.CreateOpenConnectionAsync();
        const string sql = @"
            SELECT m.id, m.title, m.media_type, m.poster_url, m.release_year,
                   COALESCE(ARRAY(
                       SELECT g.name FROM media_genres mg
                       JOIN genres g ON g.id = mg.genre_id
                       WHERE mg.media_item_id = m.id
                   ), ARRAY[]::TEXT[]) AS genres,
                   COALESCE((SELECT ROUND(AVG(r.rating)::numeric, 1) FROM reviews r WHERE r.media_item_id = m.id), 0),
                   COALESCE(NULLIF(fi.note, ''), (SELECT r2.review_text FROM reviews r2 WHERE r2.media_item_id = m.id LIMIT 1), 'Из папки вашей группы!')
            FROM folder_items fi
            JOIN group_folders gf ON gf.id = fi.folder_id
            JOIN group_members gm ON gm.group_id = gf.group_id AND gm.user_id = @uid
            JOIN media_items m ON m.id = fi.media_item_id
            WHERE fi.folder_id = @fid
            ORDER BY RANDOM()
            LIMIT 1;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("fid", folderId);
        cmd.Parameters.AddWithValue("uid", userId);

        await using var r = await cmd.ExecuteReaderAsync();
        if (await r.ReadAsync())
        {
            var id = r.GetGuid(0);
            return new WheelItem
            {
                MediaItemId = id,
                Title = r.GetString(1),
                Type = r.GetString(2),
                PosterUrl = r.IsDBNull(3) ? null : r.GetString(3),
                Year = r.IsDBNull(4) ? null : r.GetInt32(4),
                Genres = r.GetFieldValue<string[]>(5).ToList(),
                Rating = Convert.ToDouble(r.GetDecimal(6)),
                Description = r.GetString(7),
                Link = $"/Media/Details/{id}",
                Source = "folder"
            };
        }
        return null;
    }

    private static async Task<bool> IsMemberAsync(NpgsqlConnection conn, Guid groupId, Guid userId)
    {
        const string sql = "SELECT COUNT(*) FROM group_members WHERE group_id = @gid AND user_id = @uid;";
        await using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("gid", groupId);
        cmd.Parameters.AddWithValue("uid", userId);
        return Convert.ToInt64(await cmd.ExecuteScalarAsync()) > 0;
    }

    private static string GenerateInviteCode()
    {
        const string chars = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        return new string(Enumerable.Range(0, 6).Select(_ => chars[Random.Shared.Next(chars.Length)]).ToArray());
    }
}
