using System.Collections.Generic;
using Artemis.Storage.Entities.Surface;

namespace Artemis.Storage.Repositories.Interfaces;

public interface IDeviceRepository : IRepository
{
    void Add(DeviceEntity deviceEntity);
    void Remove(DeviceEntity deviceEntity);
    DeviceEntity? Get(string id);
    List<DeviceEntity> GetAll();
    void Save(DeviceEntity deviceEntity);
    void SaveRange(IEnumerable<DeviceEntity> deviceEntities);

    /// <summary>
    ///     Moves a device stored under its legacy ID to its RGB.NET device ID, keeping the old ID in
    ///     <see cref="DeviceEntity.LegacyId" />. The device is stored under the new ID and removed under the old one in one
    ///     transaction; if that fails, nothing changes, including <paramref name="deviceEntity" />.
    /// </summary>
    void ChangeToDeviceId(DeviceEntity deviceEntity, string deviceId);

    /// <summary>
    ///     Moves a device to another ID, keeping <see cref="DeviceEntity.IdKind" /> and <see cref="DeviceEntity.LegacyId" />.
    ///     The device is stored under the new ID and removed under the old one in one transaction; if that fails, nothing
    ///     changes, including <paramref name="deviceEntity" />.
    /// </summary>
    void ChangeId(DeviceEntity deviceEntity, string id);
}