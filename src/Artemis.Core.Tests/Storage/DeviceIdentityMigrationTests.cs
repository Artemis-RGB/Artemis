using Artemis.Core.Tests.Infrastructure.Services;
using Artemis.Storage;
using Artemis.Storage.Entities.Surface;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using System.Data.Common;

namespace Artemis.Core.Tests.Storage;

public class DeviceIdentityMigrationTests : IDisposable
{
    private const string MigrationBefore = "20251227175841_FixEntryTypes";

    private readonly ServiceHarness _services = new();
    private readonly string _dataFolder;

    public DeviceIdentityMigrationTests()
    {
        // A database of its own, the harness' database is already migrated
        _dataFolder = Path.Combine(_services.DataFolder, "old");
        Directory.CreateDirectory(_dataFolder);
        using ArtemisDbContext context = CreateDbContext();
        context.GetService<IMigrator>().Migrate(MigrationBefore);
    }

    [Fact]
    public void Migrating_KeepsEveryStoredValueOfADevice()
    {
        InsertDevice("Keyboard-Corsair-K95-Keyboard");
        InsertDevice("Mouse-Logitech-G502-Mouse");
        List<Dictionary<string, object?>> before = ReadDevices();

        Migrate();

        List<Dictionary<string, object?>> after = ReadDevices();
        after.Count.ShouldBe(2);
        for (int i = 0; i < before.Count; i++)
        {
            foreach ((string column, object? value) in before[i])
                after[i][column].ShouldBe(value, column);
        }
    }

    [Fact]
    public void Migrating_StoresExistingDevicesUnderTheirLegacyIdentifier()
    {
        InsertDevice("Keyboard-Corsair-K95-Keyboard");

        Migrate();

        Dictionary<string, object?> row = ReadDevices().ShouldHaveSingleItem();
        row["IdKind"].ShouldBe(0L);
        foreach (string column in new[] {"LegacyId", "Name", "Manufacturer", "Model", "DeviceType", "LastSeen"})
            row[column].ShouldBeNull(column);

        using ArtemisDbContext context = CreateDbContext();
        DeviceEntity device = context.Devices.Single();
        device.Id.ShouldBe("Keyboard-Corsair-K95-Keyboard");
        device.IdKind.ShouldBe(DeviceIdKind.Legacy);
        device.X.ShouldBe(12.5f);
        device.InputMappings.ShouldHaveSingleItem().MappedLedId.ShouldBe(2);
    }

    private ArtemisDbContext CreateDbContext()
    {
        return new ArtemisDbContext {DataFolder = _dataFolder};
    }

    private void Migrate()
    {
        using ArtemisDbContext context = CreateDbContext();
        context.Database.Migrate();
    }

    private void InsertDevice(string id)
    {
        using ArtemisDbContext context = CreateDbContext();
        context.Database.ExecuteSql($$"""
            INSERT INTO Devices (Id, DeviceProvider, X, Y, Rotation, Scale, ZIndex, RedScale, GreenScale, BlueScale, IsEnabled,
                                 PhysicalLayout, LogicalLayout, LayoutType, LayoutParameter, InputIdentifiers, InputMappings, Categories)
            VALUES ({{id}}, '62a45c0c-884c-4868-9fd2-3c5987a3b7d1', 12.5, 20, 90, 1.5, 3, 0.5, 0.75, 1, 1,
                    1, 'NA', 'Default', 'layout.xml', '[{"InputProvider":"Windows","Identifier":"HID#1234"}]',
                    '[{"OriginalLedId":1,"MappedLedId":2}]', '[1,4]')
            """);
    }

    private List<Dictionary<string, object?>> ReadDevices()
    {
        using ArtemisDbContext context = CreateDbContext();
        DbConnection connection = context.Database.GetDbConnection();
        connection.Open();
        using DbCommand command = connection.CreateCommand();
        command.CommandText = "SELECT * FROM Devices ORDER BY Id";
        using DbDataReader reader = command.ExecuteReader();

        List<Dictionary<string, object?>> rows = [];
        while (reader.Read())
        {
            Dictionary<string, object?> row = [];
            for (int i = 0; i < reader.FieldCount; i++)
                row[reader.GetName(i)] = reader.IsDBNull(i) ? null : reader.GetValue(i);
            rows.Add(row);
        }

        return rows;
    }

    public void Dispose()
    {
        _services.Dispose();
    }
}
