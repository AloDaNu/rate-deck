using System.Xml.Linq;
using MediaReviewsPortal.Data;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Npgsql;

namespace MediaReviewsPortal.Infrastructure;

public class PostgresXmlRepository : IXmlRepository
{
    private readonly IDbConnectionFactory _dbFactory;

    public PostgresXmlRepository(IDbConnectionFactory dbFactory)
    {
        _dbFactory = dbFactory;
    }

    public IReadOnlyCollection<XElement> GetAllElements()
    {
        var elements = new List<XElement>();
        try
        {
            using var conn = _dbFactory.CreateOpenConnectionAsync().GetAwaiter().GetResult();
            EnsureTableExists(conn);

            using var cmd = new NpgsqlCommand("SELECT xml FROM data_protection_keys ORDER BY created_at;", conn);
            using var reader = cmd.ExecuteReader();
            while (reader.Read())
            {
                var xml = reader.GetString(0);
                if (!string.IsNullOrWhiteSpace(xml))
                {
                    elements.Add(XElement.Parse(xml));
                }
            }
        }
        catch
        {
        }

        return elements;
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        using var conn = _dbFactory.CreateOpenConnectionAsync().GetAwaiter().GetResult();
        EnsureTableExists(conn);

        const string sql = @"
            INSERT INTO data_protection_keys (friendly_name, xml)
            VALUES (@name, @xml)
            ON CONFLICT (friendly_name) DO UPDATE SET xml = EXCLUDED.xml;";

        using var cmd = new NpgsqlCommand(sql, conn);
        cmd.Parameters.AddWithValue("name", friendlyName);
        cmd.Parameters.AddWithValue("xml", element.ToString(SaveOptions.DisableFormatting));
        cmd.ExecuteNonQuery();
    }

    private static void EnsureTableExists(NpgsqlConnection conn)
    {
        const string ddl = @"
            CREATE TABLE IF NOT EXISTS data_protection_keys (
                friendly_name TEXT PRIMARY KEY,
                xml TEXT NOT NULL,
                created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
            );";
        using var cmd = new NpgsqlCommand(ddl, conn);
        cmd.ExecuteNonQuery();
    }
}
