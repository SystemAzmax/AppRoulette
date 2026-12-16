using AppRoulette.Sync;

namespace AppRoulette.Tests.Fakes;

/// <summary>
/// テスト用の <see cref="ISyncDeviceStateStore"/> フェイク実装です。
/// 決まった端末の ID を返します。
/// </summary>
internal sealed class FakeSyncDeviceStateStore : ISyncDeviceStateStore
{
    /// <summary>
    /// 返す端末の ID を指定して初期化します。
    /// </summary>
    /// <param name="deviceId">端末の ID。</param>
    public FakeSyncDeviceStateStore(Guid deviceId)
    {
        State = new SyncDeviceState { DeviceId = deviceId };
    }

    /// <summary>覚えている値を取得します。</summary>
    public SyncDeviceState State { get; private set; }

    /// <inheritdoc />
    public Task<SyncDeviceState> LoadAsync() => Task.FromResult(State);

    /// <inheritdoc />
    public Task SaveAsync(SyncDeviceState state)
    {
        State = state;
        return Task.CompletedTask;
    }
}
