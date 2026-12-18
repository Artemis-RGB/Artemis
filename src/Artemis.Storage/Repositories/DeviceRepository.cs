using System;
using System.Collections.Generic;
using System.Linq;
using Artemis.Storage.Entities.Surface;
using Artemis.Storage.Repositories.Interfaces;
using Microsoft.EntityFrameworkCore.Storage;

namespace Artemis.Storage.Repositories;

internal class DeviceRepository(Func<ArtemisDbContext> getContext) : IDeviceRepository
{
    public void Add(DeviceEntity deviceEntity)
    {
        using ArtemisDbContext dbContext = getContext();
        dbContext.Devices.Add(deviceEntity);
        dbContext.SaveChanges();
    }

    public void Remove(DeviceEntity deviceEntity)
    {
        using ArtemisDbContext dbContext = getContext();
        dbContext.Devices.Remove(deviceEntity);
        dbContext.SaveChanges();
    }

    public DeviceEntity? Get(string id)
    {
        using ArtemisDbContext dbContext = getContext();
        return dbContext.Devices.FirstOrDefault(d => d.Id == id);
    }

    public List<DeviceEntity> GetAll()
    {
        using ArtemisDbContext dbContext = getContext();
        return dbContext.Devices.ToList();
    }
    
    public void Save(DeviceEntity deviceEntity)
    {
        using ArtemisDbContext dbContext = getContext();
        dbContext.Update(deviceEntity);
        dbContext.SaveChanges();
    }
    
    public void SaveRange(IEnumerable<DeviceEntity> deviceEntities)
    {
        using ArtemisDbContext dbContext = getContext();
        dbContext.UpdateRange(deviceEntities);
        dbContext.SaveChanges();
    }

    public void ChangeToDeviceId(DeviceEntity deviceEntity, string deviceId)
    {
        ChangeId(deviceEntity, deviceId, DeviceIdKind.DeviceId, deviceEntity.Id);
    }

    public void ChangeId(DeviceEntity deviceEntity, string id)
    {
        ChangeId(deviceEntity, id, deviceEntity.IdKind, deviceEntity.LegacyId);
    }

    private void ChangeId(DeviceEntity deviceEntity, string newId, DeviceIdKind newIdKind, string? newLegacyId)
    {
        (string id, DeviceIdKind idKind, string? legacyId) = (deviceEntity.Id, deviceEntity.IdKind, deviceEntity.LegacyId);

        using ArtemisDbContext dbContext = getContext();
        using IDbContextTransaction transaction = dbContext.Database.BeginTransaction();
        try
        {
            // The ID is the key, EF can't change it, so remove the device and add it again
            dbContext.Devices.Remove(deviceEntity);
            dbContext.SaveChanges();
            dbContext.ChangeTracker.Clear();

            deviceEntity.Id = newId;
            deviceEntity.IdKind = newIdKind;
            deviceEntity.LegacyId = newLegacyId;
            dbContext.Devices.Add(deviceEntity);
            dbContext.SaveChanges();

            transaction.Commit();
        }
        catch
        {
            (deviceEntity.Id, deviceEntity.IdKind, deviceEntity.LegacyId) = (id, idKind, legacyId);
            throw;
        }
    }
}