namespace SilentSemester.Systems.Pooling
{
    /// <summary>
    /// Implemented by pooled objects (projectiles, VFX, zombies, pickups) so they
    /// cleanly reset state each time they are reused from PoolManager.
    /// </summary>
    public interface IPoolable
    {
        void OnSpawnedFromPool();
        void OnReturnedToPool();
    }
}
