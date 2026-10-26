using CertifBuddy.Core;

namespace CertifBuddy.Infrastructure;

public sealed partial class LocalStore
{
    public void CreatePackage(
        PackageRecord package,
        IReadOnlyCollection<CardRecord> cards,
        DateTimeOffset importedAt)
    {
        ArgumentNullException.ThrowIfNull(package);
        ArgumentNullException.ThrowIfNull(cards);
        ValidateUuidV4(package.Id, nameof(package));
        if (cards.Count is < 1 or > MaximumCardsPerPackage)
        {
            throw new ArgumentOutOfRangeException(
                nameof(cards),
                $"Un paquet doit contenir entre 1 et {MaximumCardsPerPackage} cartes.");
        }

        foreach (var card in cards)
        {
            ArgumentNullException.ThrowIfNull(card);
            ValidateUuidV4(card.Id, nameof(cards));
            if (!string.Equals(card.PackageId, package.Id, StringComparison.Ordinal))
            {
                throw new ArgumentException(
                    "Toutes les cartes doivent appartenir au paquet créé.",
                    nameof(cards));
            }

            ArgumentNullException.ThrowIfNull(card.Tags);
        }

        InConnection((connection) =>
        {
            using var transaction = connection.BeginTransaction();
            try
            {
                Execute(connection, transaction, """
                    INSERT INTO packages (id, name, created_at, updated_at)
                    VALUES ($id, $name, $created_at, $updated_at);
                    """,
                    ("$id", package.Id),
                    ("$name", package.Name),
                    ("$created_at", FormatDate(package.CreatedAt)),
                    ("$updated_at", FormatDate(package.UpdatedAt)));

                foreach (var card in cards)
                {
                    Execute(connection, transaction, """
                        INSERT INTO cards (
                            id, package_id, position, question, answer,
                            explanation, language, created_at
                        ) VALUES (
                            $id, $package_id, $position, $question, $answer,
                            $explanation, $language, $created_at
                        );
                        """,
                        ("$id", card.Id),
                        ("$package_id", card.PackageId),
                        ("$position", card.Position),
                        ("$question", card.Question),
                        ("$answer", card.Answer),
                        ("$explanation", card.Explanation),
                        ("$language", card.Language),
                        ("$created_at", FormatDate(card.CreatedAt)));

                    Execute(connection, transaction, """
                        INSERT INTO card_review_state (card_id, level, due_at, last_reviewed_at)
                        VALUES ($card_id, 0, $due_at, NULL);
                        """,
                        ("$card_id", card.Id),
                        ("$due_at", FormatDate(importedAt)));

                    for (var position = 0; position < card.Tags.Count; position++)
                    {
                        Execute(connection, transaction, """
                            INSERT INTO card_tags (card_id, tag, position)
                            VALUES ($card_id, $tag, $position);
                            """,
                            ("$card_id", card.Id),
                            ("$tag", card.Tags[position]),
                            ("$position", position));
                    }
                }

                transaction.Commit();
            }
            catch
            {
                transaction.Rollback();
                throw;
            }

            return true;
        });
    }

    public IReadOnlyList<PackageRecord> GetPackages()
    {
        return InConnection(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT id, name, created_at, updated_at
                FROM packages
                ORDER BY created_at, id;
                """;
            using var reader = command.ExecuteReader();
            var packages = new List<PackageRecord>();
            while (reader.Read())
            {
                packages.Add(new PackageRecord(
                    reader.GetString(0),
                    reader.GetString(1),
                    ParseDate(reader.GetString(2)),
                    ParseDate(reader.GetString(3))));
            }

            return packages
                .OrderBy(package => package.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(package => package.Id, StringComparer.Ordinal)
                .ToArray();
        });
    }

    public IReadOnlyList<PackageSummary> GetPackageSummaries()
    {
        return InConnection(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT packages.id, packages.name, packages.created_at, packages.updated_at,
                       COUNT(cards.id)
                FROM packages
                LEFT JOIN cards ON cards.package_id = packages.id
                GROUP BY packages.id, packages.name, packages.created_at, packages.updated_at
                ORDER BY packages.created_at, packages.id;
                """;
            using var reader = command.ExecuteReader();
            var summaries = new List<PackageSummary>();
            while (reader.Read())
            {
                summaries.Add(new PackageSummary(
                    new PackageRecord(
                        reader.GetString(0),
                        reader.GetString(1),
                        ParseDate(reader.GetString(2)),
                        ParseDate(reader.GetString(3))),
                    reader.GetInt32(4)));
            }

            return summaries
                .OrderBy(summary => summary.Package.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(summary => summary.Package.Id, StringComparer.Ordinal)
                .ToArray();
        });
    }

    public PackageRecord? GetPackage(string packageId)
    {
        return InConnection(connection =>
        {
            using var command = connection.CreateCommand();
            command.CommandText = """
                SELECT id, name, created_at, updated_at
                FROM packages
                WHERE id = $id;
                """;
            command.Parameters.AddWithValue("$id", packageId);
            using var reader = command.ExecuteReader();
            return reader.Read()
                ? new PackageRecord(
                    reader.GetString(0),
                    reader.GetString(1),
                    ParseDate(reader.GetString(2)),
                    ParseDate(reader.GetString(3)))
                : null;
        });
    }

    public bool RenamePackage(string packageId, string name)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        ArgumentNullException.ThrowIfNull(name);
        var normalizedName = name.Trim();
        var characterCount = normalizedName.EnumerateRunes().Count();
        if (characterCount is < 1 or > 100)
        {
            throw new ArgumentException(
                "Le nom du paquet doit contenir entre 1 et 100 caractères après suppression des espaces superflus.",
                nameof(name));
        }

        return InConnection(connection =>
            Execute(
                connection,
                null,
                """
                UPDATE packages
                SET name = $name, updated_at = $updated_at
                WHERE id = $id;
                """,
                ("$name", normalizedName),
                ("$updated_at", FormatDate(DateTimeOffset.UtcNow)),
                ("$id", packageId)) > 0);
    }

    public bool DeletePackage(string packageId)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(packageId);
        return InConnection(connection =>
        {
            using var transaction = connection.BeginTransaction();
            try
            {
                Execute(
                    connection,
                    transaction,
                    """
                    UPDATE app_settings
                    SET assistant_enabled = 0
                    WHERE active_package_id = $id;
                    """,
                    ("$id", packageId));
                var deleted = Execute(
                    connection,
                    transaction,
                    "DELETE FROM packages WHERE id = $id;",
                    ("$id", packageId)) > 0;
                transaction.Commit();
                return deleted;
            }
            catch
            {
                transaction.Rollback();
                throw;
            }
        });
    }
}
