import 'refresh_lock.dart';

RefreshLock createPlatformRefreshLock() => InProcessRefreshLock();

/// Single process on phones: always the owner.
TabLocks createPlatformTabLocks() => _AlwaysOwner();

class _AlwaysOwner implements TabLocks {
  @override
  Future<bool> claimForLifetime(String name) async => true;
}
