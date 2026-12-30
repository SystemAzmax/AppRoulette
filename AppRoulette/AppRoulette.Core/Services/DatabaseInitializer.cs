using AppRoulette.Sync;
using Microsoft.Data.Sqlite;

namespace AppRoulette.Services;

/// <summary>
/// SQLite データベースの初期化を担当するクラス。
/// アプリケーション起動時に一度だけ実行され、テーブルが存在しない場合は自動作成します。
/// WinUI に依存しない設計で、将来的に MAUI への移植を想定しています。
/// </summary>
public class DatabaseInitializer
{
    /// <summary>
    /// SQLite データベースファイルの名前。
    /// </summary>
    private const string DB_FILE_NAME = "roulette.db";

    /// <summary>
    /// 初回のテンプレートを入れるかどうかの判定を済ませたことを覚えておく設定のキー。
    /// </summary>
    public const string INITIAL_SETUP_DONE_KEY = "InitialSetupDone";

    /// <summary>
    /// データベースが既に初期化済みかどうかを示すフラグ。
    /// </summary>
    private static bool _isInitialized;

    /// <summary>
    /// 初期化処理用のロック。複数スレッドからのアクセスを防ぐ。
    /// </summary>
    private static readonly object _lockObject = new();

    /// <summary>
    /// SQLite データベースの接続文字列を取得します。
    /// </summary>
    /// <returns>データベース接続文字列。</returns>
    public static string GetConnectionString()
    {
        string dbPath = GetDatabasePath();
        var builder = new SqliteConnectionStringBuilder
        {
            DataSource = dbPath,
            Mode = SqliteOpenMode.ReadWriteCreate
        };
        return builder.ConnectionString;
    }

    /// <summary>
    /// データベースファイルのフルパスを取得します。
    /// </summary>
    /// <returns>データベースファイルの完全パス。</returns>
    public static string GetDatabasePath()
    {
        string localFolderPath = Path.Combine(
            Environment.GetFolderPath(
                Environment.SpecialFolder.LocalApplicationData),
            "AppRoulette");
        Directory.CreateDirectory(localFolderPath);
        return Path.Combine(localFolderPath, DB_FILE_NAME);
    }

    /// <summary>
    /// データベースを非同期で初期化します。
    /// 複数回呼び出された場合でも、実際の初期化は一度だけ実行されます。
    /// </summary>
    /// <returns>初期化が成功したかどうかを示すタスク。</returns>
    public static async Task InitializeAsync()
    {
        // 既に初期化済みならすぐに返す
        if (_isInitialized)
        {
            return;
        }

        // 複数スレッドが同時にアクセスしないようロック
        lock (_lockObject)
        {
            // ロック内で再度確認（Double-check locking pattern）
            if (_isInitialized)
            {
                return;
            }

            try
            {
                // 同期的にデータベースを初期化
                InitializeDatabase(GetConnectionString());

                // 初期化完了フラグを設定
                _isInitialized = true;
            }
            catch (Exception)
            {
                throw;
            }
        }

        // 非同期の処理として完了を返す
        await Task.CompletedTask;
    }

    /// <summary>
    /// 指定したデータベースの同期初期化処理を実行します。
    /// テーブルが存在しない場合は自動作成し、足りない列を追加します。
    /// テストでは、一時ファイルのデータベースに対して呼び出します。
    /// </summary>
    /// <param name="connectionString">初期化するデータベースの接続文字列。</param>
    public static void InitializeDatabase(string connectionString)
    {
        using var connection = new SqliteConnection(connectionString);
        connection.Open();

        // 列の追加から移行までを 1 つにまとめる。途中で止まっても元のままなので、
        // 次の起動で、列が無いことを見て移行をやり直せる
        using var transaction = connection.BeginTransaction();
        Execute(
            connection,
            transaction,
            @"
            CREATE TABLE IF NOT EXISTS Groups (
                Id INTEGER PRIMARY KEY,
                DisplayName TEXT NOT NULL,
                SortOrder INTEGER NOT NULL DEFAULT 0,
                IsDeleted INTEGER NOT NULL DEFAULT 0,
                ExcludeOnWin INTEGER NOT NULL DEFAULT 0,
                Uuid TEXT,
                CreatedAt TEXT,
                UpdatedAt TEXT,
                UpdatedBy TEXT,
                DeletedAt TEXT
            );

            CREATE TABLE IF NOT EXISTS Items (
                Id INTEGER PRIMARY KEY AUTOINCREMENT,
                Label TEXT NOT NULL,
                Weight INTEGER NOT NULL,
                [GroupId] INTEGER NOT NULL,
                IsEnabled INTEGER NOT NULL DEFAULT 1,
                Uuid TEXT
            );

            CREATE TABLE IF NOT EXISTS AppSettings (
                Key TEXT PRIMARY KEY,
                Value TEXT NOT NULL
            );

            -- この端末で回した結果（S3 で追加。shared/sync-format.md 2.3）
            CREATE TABLE IF NOT EXISTS History (
                Uuid TEXT PRIMARY KEY,
                RouletteUuid TEXT NOT NULL,
                ItemUuid TEXT NOT NULL,
                Label TEXT NOT NULL,
                SpunAt TEXT NOT NULL
            );");

        // 足りない列を足す。足したときは true
        bool EnsureColumn(string table, string column, string definition) =>
            AddColumnIfMissing(
                connection, transaction, table, column, definition);

        if (EnsureColumn("Groups", "SortOrder", "INTEGER NOT NULL DEFAULT 0"))
        {
            // 並び順を持たない、とても古い版のデータは、番号の順に並べる
            Execute(
                connection,
                transaction,
                "UPDATE Groups SET SortOrder = Id;");
        }

        EnsureColumn("Groups", "IsDeleted", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn("Groups", "ExcludeOnWin", "INTEGER NOT NULL DEFAULT 0");
        EnsureColumn("Items", "IsEnabled", "INTEGER NOT NULL DEFAULT 1");

        // 同期形式 v1 のための列（S3 で追加）
        var isUpgrading = EnsureColumn("Groups", "Uuid", "TEXT");
        EnsureColumn("Groups", "CreatedAt", "TEXT");
        EnsureColumn("Groups", "UpdatedAt", "TEXT");
        EnsureColumn("Groups", "UpdatedBy", "TEXT");
        EnsureColumn("Groups", "DeletedAt", "TEXT");
        EnsureColumn("Items", "Uuid", "TEXT");

        AssignMissingValues(connection, transaction);
        if (isUpgrading)
        {
            MigrateFromVersion1(connection, transaction);
        }

        Execute(
            connection,
            transaction,
            @"CREATE UNIQUE INDEX IF NOT EXISTS IX_Groups_Uuid
              ON Groups (Uuid);");
        transaction.Commit();

        connection.Close();
    }

    /// <summary>
    /// UUID と日時がまだ無いリストと項目に、新しい値を入れます。
    /// 今の版より前に作ったデータに使います。
    /// </summary>
    /// <param name="connection">SQLite 接続。</param>
    /// <param name="transaction">トランザクション。</param>
    private static void AssignMissingValues(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        foreach (var table in new[] { "Groups", "Items" })
        {
            foreach (var id in SelectIds(
                connection,
                transaction,
                $"SELECT Id FROM {table} WHERE Uuid IS NULL;"))
            {
                using var update = connection.CreateCommand();
                update.Transaction = transaction;
                update.CommandText =
                    $"UPDATE {table} SET Uuid = @uuid WHERE Id = @id;";
                update.Parameters.AddWithValue(
                    "@uuid",
                    SyncFormat.IdText(Guid.NewGuid()));
                update.Parameters.AddWithValue("@id", id);
                _ = update.ExecuteNonQuery();
            }
        }

        using var stamp = connection.CreateCommand();
        stamp.Transaction = transaction;
        stamp.CommandText = @"
            UPDATE Groups SET CreatedAt = @now WHERE CreatedAt IS NULL;
            UPDATE Groups SET UpdatedAt = @now WHERE UpdatedAt IS NULL;";
        stamp.Parameters.AddWithValue(
            "@now",
            SyncTimestamp.Format(SyncTimestamp.Now()));
        _ = stamp.ExecuteNonQuery();
    }

    /// <summary>
    /// 今の版より前（同期形式 v1 を持たない版）のデータを移行します。
    /// 表示中のリストの並び順を 0 から振り直し（2.2）、
    /// リストがあれば初回のテンプレートは入れないことにします。
    /// 今の版より前に削除したリストは、削除の記録にはしません（同期には出さない）。
    /// </summary>
    /// <param name="connection">SQLite 接続。</param>
    /// <param name="transaction">トランザクション。</param>
    private static void MigrateFromVersion1(
        SqliteConnection connection,
        SqliteTransaction transaction)
    {
        // 古い版は起動のたびに、並び順が 0 のリストを番号の位置に並べていたので、それに合わせる
        var liveIds = SelectIds(
            connection,
            transaction,
            @"SELECT Id FROM Groups WHERE IsDeleted = 0
              ORDER BY
                  CASE WHEN SortOrder = 0 THEN Id ELSE SortOrder END,
                  Id;");
        for (var i = 0; i < liveIds.Count; i++)
        {
            using var update = connection.CreateCommand();
            update.Transaction = transaction;
            update.CommandText =
                "UPDATE Groups SET SortOrder = @sortOrder WHERE Id = @id;";
            update.Parameters.AddWithValue("@sortOrder", i);
            update.Parameters.AddWithValue("@id", liveIds[i]);
            _ = update.ExecuteNonQuery();
        }

        var hasGroups = SelectIds(
            connection,
            transaction,
            "SELECT Id FROM Groups LIMIT 1;").Count > 0;
        if (hasGroups)
        {
            using var setting = connection.CreateCommand();
            setting.Transaction = transaction;
            setting.CommandText = @"
                INSERT INTO AppSettings (Key, Value)
                VALUES (@key, '1')
                ON CONFLICT(Key) DO UPDATE SET Value = excluded.Value;";
            setting.Parameters.AddWithValue("@key", INITIAL_SETUP_DONE_KEY);
            _ = setting.ExecuteNonQuery();
        }
    }

    /// <summary>
    /// 整数の ID を選ぶ SQL を実行し、結果を一覧で取得します。
    /// </summary>
    /// <param name="connection">SQLite 接続。</param>
    /// <param name="transaction">トランザクション。</param>
    /// <param name="sql">実行する SQL。</param>
    /// <returns>ID の一覧。</returns>
    private static List<long> SelectIds(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string sql)
    {
        using var select = connection.CreateCommand();
        select.Transaction = transaction;
        select.CommandText = sql;
        using var reader = select.ExecuteReader();
        var ids = new List<long>();
        while (reader.Read())
        {
            ids.Add(reader.GetInt64(0));
        }

        return ids;
    }

    /// <summary>
    /// 結果を返さない SQL を実行します。
    /// </summary>
    /// <param name="connection">SQLite 接続。</param>
    /// <param name="transaction">トランザクション。</param>
    /// <param name="sql">実行する SQL。</param>
    private static void Execute(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string sql)
    {
        using var command = connection.CreateCommand();
        command.Transaction = transaction;
        command.CommandText = sql;
        _ = command.ExecuteNonQuery();
    }

    /// <summary>
    /// 指定されたテーブルに指定された列が存在しない場合に追加します。
    /// </summary>
    /// <param name="connection">SQLite 接続。</param>
    /// <param name="transaction">トランザクション。</param>
    /// <param name="tableName">対象のテーブル名。</param>
    /// <param name="columnName">追加する列名。</param>
    /// <param name="definition">列定義。</param>
    /// <returns>列を追加した場合は <c>true</c>、もともとあった場合は <c>false</c>。</returns>
    private static bool AddColumnIfMissing(
        SqliteConnection connection,
        SqliteTransaction transaction,
        string tableName,
        string columnName,
        string definition)
    {
        using var checkCommand = connection.CreateCommand();
        checkCommand.Transaction = transaction;
        checkCommand.CommandText = $"PRAGMA table_info({tableName});";

        using var reader = checkCommand.ExecuteReader();
        while (reader.Read())
        {
            if (string.Equals(
                reader.GetString(1),
                columnName,
                StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        Execute(
            connection,
            transaction,
            $"ALTER TABLE {tableName} ADD COLUMN {columnName} {definition};");
        return true;
    }
}
