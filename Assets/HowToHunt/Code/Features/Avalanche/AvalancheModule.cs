using FishNet.Managing;
using HowToHunt.Avalanche;
using HowToHunt.Core;
using HowToHunt.Net;

[assembly: FeatureModule(typeof(AvalancheModule))]

namespace HowToHunt.Avalanche
{
    /// <summary>
    /// Snowballs and avalanches on the Mountains' peak (owner, 2026-12-01): <see cref="Snowballs"/> rolls them on every
    /// machine and decides hits on the host; <see cref="SnowballRenderer"/> draws them. Explosions on the snow set off
    /// avalanches (PlayerTools.HostExplosion).
    /// </summary>
    public sealed class AvalancheModule : IFeatureModule
    {
        public string Id => "avalanche";
        public int Order => 45;

        public void Register(ModuleRegistrar r) => Snowballs.Register(r);

        public void Initialize()
        {
            Game.Root.gameObject.AddComponent<SnowballRenderer>();
            NetSession.ManagerCreated += OnManagerCreated;
            NetSession.SessionEnded += Snowballs.Detach;
        }

        public void Shutdown()
        {
            NetSession.ManagerCreated -= OnManagerCreated;
            NetSession.SessionEnded -= Snowballs.Detach;
            Snowballs.Detach();
        }

        private static void OnManagerCreated(NetworkManager m) => Snowballs.Attach(m);
    }
}
