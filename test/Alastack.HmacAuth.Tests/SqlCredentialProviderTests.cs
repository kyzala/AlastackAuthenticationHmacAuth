using System.Collections;
using System.Data;
using System.Data.Common;
using Alastack.HmacAuth.AspNetCore;
using Alastack.HmacAuth.Sql;

// The ADO.NET fakes only need to satisfy the interfaces; nullability annotations are intentionally relaxed.
#pragma warning disable CS8765, CS8766, CS8767

namespace Alastack.HmacAuth.Tests;

public class SqlCredentialProviderTests
{
    [Fact]
    public async Task GetCredentialAsync_MapsColumnsCaseInsensitively_AndSkipsUnknownAndDBNull()
    {
        FakeDbConnection.Reset();
        FakeDbConnection.Reader = new FakeDbDataReader(
            new[] { "APPID", "appsecret", "UnknownColumn", "HmacAlgorithm" },
            new[] { new object?[] { "id1", "secret1", "ignored", DBNull.Value } });
        var provider = CreateProvider();

        var credential = await provider.GetCredentialAsync("id1");

        Assert.NotNull(credential);
        Assert.Equal("id1", credential!.AppId);
        Assert.Equal("secret1", credential.AppSecret);
        Assert.Equal("HMACSHA256", credential.HmacAlgorithm);
        Assert.Equal("fake-connection", FakeDbConnection.LastConnectionString);
        Assert.Equal("select * from credentials where Id = @Id", FakeDbConnection.LastCommandText);
        Assert.Equal("Id", FakeDbConnection.LastParameterName);
        Assert.Equal("id1", FakeDbConnection.LastParameterValue);
        Assert.Equal(1, FakeDbConnection.OpenCount);
    }

    [Fact]
    public async Task GetCredentialAsync_NoRows_ReturnsNull()
    {
        FakeDbConnection.Reset();
        FakeDbConnection.Reader = new FakeDbDataReader(new[] { "AppId" }, Array.Empty<object?[]>());
        var provider = CreateProvider();

        Assert.Null(await provider.GetCredentialAsync("missing"));
    }

    [Fact]
    public async Task GetCredentialAsync_ConvertsValuesAndSkipsReadOnlyProperties()
    {
        FakeDbConnection.Reset();
        FakeDbConnection.Reader = new FakeDbDataReader(
            new[] { "Name", "Port", "Enabled", "ReadOnly" },
            new[] { new object?[] { 123, 8080L, "true", "ignored" } });
        var provider = new SqlCredentialProvider<TestCredential, FakeDbConnection>(
            new SqlCredentialProviderSettings { ConnectionString = "fake", Sql = "select" });

        var credential = await provider.GetCredentialAsync("id1");

        Assert.NotNull(credential);
        Assert.Equal("123", credential!.Name);
        Assert.Equal(8080, credential.Port);
        Assert.True(credential.Enabled);
        Assert.Equal("ignored", credential.ReadOnly);
    }

    [Fact]
    public async Task GetCredentialAsync_NonDbConnection_MapsRow()
    {
        FakeDbConnection.Reset();
        FakeDbConnection.Reader = new FakeDbDataReader(
            new[] { "AppId", "AppSecret" },
            new[] { new object?[] { "id2", "secret2" } });
        var provider = new SqlCredentialProvider<HmacCredential, FakeSyncConnection>(
            new SqlCredentialProviderSettings { ConnectionString = "fake", Sql = "select" });

        var credential = await provider.GetCredentialAsync("id2");

        Assert.NotNull(credential);
        Assert.Equal("id2", credential!.AppId);
        Assert.Equal("secret2", credential.AppSecret);
    }

    private static SqlCredentialProvider<HmacCredential, FakeDbConnection> CreateProvider()
        => new(new SqlCredentialProviderSettings
        {
            ConnectionString = "fake-connection",
            Sql = "select * from credentials where Id = @Id"
        });

    private sealed class TestCredential
    {
        public string? Name { get; set; }

        public int Port { get; set; }

        public bool Enabled { get; set; }

        public string ReadOnly => "ignored";
    }

    private sealed class FakeDbConnection : DbConnection
    {
        private string _connectionString = String.Empty;
        private ConnectionState _state = ConnectionState.Closed;

        public static FakeDbDataReader? Reader { get; set; }

        public static string? LastConnectionString { get; private set; }

        public static string? LastCommandText { get; set; }

        public static string? LastParameterName { get; set; }

        public static object? LastParameterValue { get; set; }

        public static int OpenCount { get; private set; }

        public override string ConnectionString
        {
            get => _connectionString;
            set
            {
                _connectionString = value;
                LastConnectionString = value;
            }
        }

        public override string Database => "fake";

        public override string DataSource => "fake";

        public override string ServerVersion => "1.0";

        public override ConnectionState State => _state;

        public static void Reset()
        {
            Reader = null;
            LastConnectionString = null;
            LastCommandText = null;
            LastParameterName = null;
            LastParameterValue = null;
            OpenCount = 0;
        }

        public static DbDataReader CreateReader()
            => Reader ?? throw new InvalidOperationException("The fake reader was not configured.");

        public override void ChangeDatabase(string databaseName)
        {
        }

        public override void Close() => _state = ConnectionState.Closed;

        public override void Open() => _state = ConnectionState.Open;

        public override Task OpenAsync(CancellationToken cancellationToken)
        {
            OpenCount++;
            _state = ConnectionState.Open;
            return Task.CompletedTask;
        }

        protected override DbTransaction BeginDbTransaction(IsolationLevel isolationLevel)
            => throw new NotSupportedException();

        protected override DbCommand CreateDbCommand() => new FakeDbCommand();
    }

    private sealed class FakeDbCommand : DbCommand
    {
        public override string CommandText { get; set; } = String.Empty;

        public override int CommandTimeout { get; set; }

        public override CommandType CommandType { get; set; }

        public override bool DesignTimeVisible { get; set; }

        public override UpdateRowSource UpdatedRowSource { get; set; }

        protected override DbConnection? DbConnection { get; set; }

        protected override DbParameterCollection DbParameterCollection { get; } = new FakeDbParameterCollection();

        protected override DbTransaction? DbTransaction { get; set; }

        public override void Cancel()
        {
        }

        public override void Prepare()
        {
        }

        public override int ExecuteNonQuery() => throw new NotSupportedException();

        public override object? ExecuteScalar() => throw new NotSupportedException();

        protected override DbParameter CreateDbParameter() => new FakeDbParameter();

        protected override DbDataReader ExecuteDbDataReader(CommandBehavior behavior)
        {
            FakeDbConnection.LastCommandText = CommandText;
            if (DbParameterCollection.Count > 0)
            {
                var parameter = DbParameterCollection[0];
                FakeDbConnection.LastParameterName = parameter.ParameterName;
                FakeDbConnection.LastParameterValue = parameter.Value;
            }
            return FakeDbConnection.CreateReader();
        }

        protected override Task<DbDataReader> ExecuteDbDataReaderAsync(CommandBehavior behavior, CancellationToken cancellationToken)
            => Task.FromResult(ExecuteDbDataReader(behavior));
    }

    private sealed class FakeDbParameter : DbParameter
    {
        public override DbType DbType { get; set; }

        public override ParameterDirection Direction { get; set; } = ParameterDirection.Input;

        public override bool IsNullable { get; set; }

        public override string ParameterName { get; set; } = String.Empty;

        public override int Size { get; set; }

        public override string SourceColumn { get; set; } = String.Empty;

        public override bool SourceColumnNullMapping { get; set; }

        public override object? Value { get; set; }

        public override void ResetDbType() => DbType = DbType.String;
    }

    private sealed class FakeDbParameterCollection : DbParameterCollection
    {
        private readonly List<DbParameter> _items = new();

        public override int Count => _items.Count;

        public override object SyncRoot => _items;

        public override int Add(object value)
        {
            _items.Add((DbParameter)value);
            return _items.Count - 1;
        }

        public override void AddRange(Array values)
        {
            foreach (var value in values)
            {
                Add(value!);
            }
        }

        public override void Clear() => _items.Clear();

        public override bool Contains(object value) => _items.Contains((DbParameter)value);

        public override bool Contains(string value) => IndexOf(value) >= 0;

        public override void CopyTo(Array array, int index) => ((ICollection)_items).CopyTo(array, index);

        public override IEnumerator GetEnumerator() => _items.GetEnumerator();

        public override int IndexOf(object value) => _items.IndexOf((DbParameter)value);

        public override int IndexOf(string parameterName)
            => _items.FindIndex(item => String.Equals(item.ParameterName, parameterName, StringComparison.OrdinalIgnoreCase));

        public override void Insert(int index, object value) => _items.Insert(index, (DbParameter)value);

        public override void Remove(object value) => _items.Remove((DbParameter)value);

        public override void RemoveAt(int index) => _items.RemoveAt(index);

        public override void RemoveAt(string parameterName) => _items.RemoveAt(IndexOf(parameterName));

        protected override DbParameter GetParameter(int index) => _items[index];

        protected override DbParameter GetParameter(string parameterName) => _items[IndexOf(parameterName)];

        protected override void SetParameter(int index, DbParameter value) => _items[index] = value;

        protected override void SetParameter(string parameterName, DbParameter value) => _items[IndexOf(parameterName)] = value;
    }

    private sealed class FakeDbDataReader : DbDataReader
    {
        private readonly string[] _names;
        private readonly object?[][] _rows;
        private int _index = -1;

        public FakeDbDataReader(string[] names, object?[][] rows)
        {
            _names = names;
            _rows = rows;
        }

        public override int FieldCount => _names.Length;

        public override bool HasRows => _rows.Length > 0;

        public override bool IsClosed => false;

        public override int Depth => 0;

        public override int RecordsAffected => -1;

        public override object this[int ordinal] => GetValue(ordinal);

        public override object this[string name] => GetValue(GetOrdinal(name));

        public override bool Read() => ++_index < _rows.Length;

        public override Task<bool> ReadAsync(CancellationToken cancellationToken) => Task.FromResult(Read());

        public override bool NextResult() => false;

        public override string GetName(int ordinal) => _names[ordinal];

        public override int GetOrdinal(string name)
            => Array.FindIndex(_names, item => String.Equals(item, name, StringComparison.OrdinalIgnoreCase));

        public override object GetValue(int ordinal) => _rows[_index][ordinal]!;

        public override int GetValues(object[] values)
        {
            var count = Math.Min(values.Length, _names.Length);
            for (var i = 0; i < count; i++)
            {
                values[i] = GetValue(i);
            }
            return count;
        }

        public override bool IsDBNull(int ordinal) => _rows[_index][ordinal] is DBNull;

        public override Type GetFieldType(int ordinal) => _rows[_index][ordinal]?.GetType() ?? typeof(object);

        public override string GetDataTypeName(int ordinal) => GetFieldType(ordinal).Name;

        public override IEnumerator GetEnumerator() => _rows[_index].GetEnumerator();

        public override bool GetBoolean(int ordinal) => (bool)GetValue(ordinal);

        public override byte GetByte(int ordinal) => (byte)GetValue(ordinal);

        public override long GetBytes(int ordinal, long dataOffset, byte[]? buffer, int bufferOffset, int length)
            => throw new NotSupportedException();

        public override char GetChar(int ordinal) => (char)GetValue(ordinal);

        public override long GetChars(int ordinal, long dataOffset, char[]? buffer, int bufferOffset, int length)
            => throw new NotSupportedException();

        public override DateTime GetDateTime(int ordinal) => (DateTime)GetValue(ordinal);

        public override decimal GetDecimal(int ordinal) => (decimal)GetValue(ordinal);

        public override double GetDouble(int ordinal) => (double)GetValue(ordinal);

        public override float GetFloat(int ordinal) => (float)GetValue(ordinal);

        public override Guid GetGuid(int ordinal) => (Guid)GetValue(ordinal);

        public override short GetInt16(int ordinal) => (short)GetValue(ordinal);

        public override int GetInt32(int ordinal) => (int)GetValue(ordinal);

        public override long GetInt64(int ordinal) => (long)GetValue(ordinal);

        public override string GetString(int ordinal) => (string)GetValue(ordinal);
    }

    private sealed class FakeSyncConnection : IDbConnection
    {
        public string ConnectionString { get; set; } = String.Empty;

        public int ConnectionTimeout => 0;

        public string Database => "fake";

        public ConnectionState State { get; private set; } = ConnectionState.Closed;

        public IDbTransaction BeginTransaction() => throw new NotSupportedException();

        public IDbTransaction BeginTransaction(IsolationLevel il) => throw new NotSupportedException();

        public void ChangeDatabase(string databaseName)
        {
        }

        public void Close() => State = ConnectionState.Closed;

        public IDbCommand CreateCommand() => new FakeSyncCommand();

        public void Open() => State = ConnectionState.Open;

        public void Dispose()
        {
        }
    }

    private sealed class FakeSyncCommand : IDbCommand
    {
        public string CommandText { get; set; } = String.Empty;

        public int CommandTimeout { get; set; }

        public CommandType CommandType { get; set; }

        public IDbConnection? Connection { get; set; }

        public IDataParameterCollection Parameters { get; } = new FakeDataParameterCollection();

        public IDbTransaction? Transaction { get; set; }

        public UpdateRowSource UpdatedRowSource { get; set; }

        public void Cancel()
        {
        }

        public IDbDataParameter CreateParameter() => new FakeDataParameter();

        public void Dispose()
        {
        }

        public int ExecuteNonQuery() => throw new NotSupportedException();

        public IDataReader ExecuteReader() => ExecuteReader(CommandBehavior.Default);

        public IDataReader ExecuteReader(CommandBehavior behavior) => FakeDbConnection.CreateReader();

        public object? ExecuteScalar() => throw new NotSupportedException();

        public void Prepare()
        {
        }
    }

    private sealed class FakeDataParameter : IDbDataParameter
    {
        public DbType DbType { get; set; }

        public ParameterDirection Direction { get; set; } = ParameterDirection.Input;

        public bool IsNullable { get; set; }

        public string ParameterName { get; set; } = String.Empty;

        public string SourceColumn { get; set; } = String.Empty;

        public DataRowVersion SourceVersion { get; set; } = DataRowVersion.Current;

        public object? Value { get; set; }

        public byte Precision { get; set; }

        public byte Scale { get; set; }

        public int Size { get; set; }
    }

    private sealed class FakeDataParameterCollection : IDataParameterCollection
    {
        private readonly List<IDataParameter> _items = new();

        public object? this[string parameterName]
        {
            get => _items[IndexOf(parameterName)];
            set
            {
                var index = IndexOf(parameterName);
                _items[index] = (IDataParameter)value!;
            }
        }

        public object? this[int index]
        {
            get => _items[index];
            set => _items[index] = (IDataParameter)value!;
        }

        public bool IsFixedSize => false;

        public bool IsReadOnly => false;

        public int Count => _items.Count;

        public object SyncRoot => _items;

        public bool IsSynchronized => false;

        public int Add(object? value)
        {
            _items.Add((IDataParameter)value!);
            return _items.Count - 1;
        }

        public void Clear() => _items.Clear();

        public bool Contains(object? value) => _items.Contains((IDataParameter)value!);

        public bool Contains(string parameterName) => IndexOf(parameterName) >= 0;

        public void CopyTo(Array array, int index) => ((ICollection)_items).CopyTo(array, index);

        public IEnumerator GetEnumerator() => _items.GetEnumerator();

        public int IndexOf(object? value) => _items.IndexOf((IDataParameter)value!);

        public int IndexOf(string parameterName)
            => _items.FindIndex(item => String.Equals(item.ParameterName, parameterName, StringComparison.OrdinalIgnoreCase));

        public void Insert(int index, object? value) => _items.Insert(index, (IDataParameter)value!);

        public void Remove(object? value) => _items.Remove((IDataParameter)value!);

        public void RemoveAt(int index) => _items.RemoveAt(index);

        public void RemoveAt(string parameterName) => _items.RemoveAt(IndexOf(parameterName));
    }
}
