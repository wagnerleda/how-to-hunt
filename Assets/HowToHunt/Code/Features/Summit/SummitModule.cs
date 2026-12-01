using FishNet.Managing;
using HowToHunt.Core;
using HowToHunt.Economy;
using HowToHunt.Net;
using HowToHunt.Summit;

[assembly: FeatureModule(typeof(SummitModule))]

namespace HowToHunt.Summit
{
    /// <summary>
    /// The Yeti's rite on the Mountains' summit (owner, 2026-12-01): its boss fight in phases, after a famous boss fight
    /// adapted to the game. <see cref="YetiRite"/> runs it on the host, <see cref="RiteHazards"/> rains ice and spreads
    /// frost, <see cref="RiteRenderer"/> and <see cref="RiteHud"/> show it, <see cref="RiteInteraction"/> is the Interact
    /// prompt at the pyramid, and <see cref="FurCapes"/> dresses the hunters who won the Yeti's fur.
    /// </summary>
    public sealed class SummitModule : IFeatureModule
    {
        public string Id => "summit";
        public int Order => 46;

        public void Register(ModuleRegistrar r)
        {
            YetiRite.Register(r);
            RiteHazards.Register(r);
            r.Cvar(RiteRenderer.MusicVolume);
        }

        public void Initialize()
        {
            Game.Root.gameObject.AddComponent<RiteRenderer>();
            Game.Root.gameObject.AddComponent<RiteHud>();
            Game.Root.gameObject.AddComponent<FurCapes>();
            EconomyHud.FeaturePrompt = RiteInteraction.Prompt;
            EconomyHud.FeatureInteract = RiteInteraction.Interact;
            NetSession.ManagerCreated += OnManagerCreated;
            NetSession.SessionEnded += OnSessionEnded;
        }

        public void Shutdown()
        {
            NetSession.ManagerCreated -= OnManagerCreated;
            NetSession.SessionEnded -= OnSessionEnded;
            OnSessionEnded();
            EconomyHud.FeaturePrompt = null;
            EconomyHud.FeatureInteract = null;
        }

        private static void OnManagerCreated(NetworkManager m)
        {
            RiteHazards.Attach(m);
            YetiRite.Attach(m);
            FurCapes.Attach(m);
        }

        private static void OnSessionEnded()
        {
            YetiRite.Detach();
            RiteHazards.Detach();
            FurCapes.Detach();
        }
    }
}
