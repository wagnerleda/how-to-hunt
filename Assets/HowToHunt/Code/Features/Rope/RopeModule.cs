using FishNet.Managing;
using HowToHunt.Core;
using HowToHunt.Economy;
using HowToHunt.Net;
using HowToHunt.Player;
using HowToHunt.Rope;

[assembly: FeatureModule(typeof(RopeModule))]

namespace HowToHunt.Rope
{
    /// <summary>
    /// Climbing ropes between two hunters (owner, 2026-12-01). <see cref="Ropes"/> keeps who is roped to whom (the host
    /// decides) and gives the movement its rope (PlayerMotor.Tethers → Sim/Movement/Tether.cs); <see cref="RopeInteraction"/>
    /// adds the Interact prompt; <see cref="RopeRenderer"/> and <see cref="RopeHud"/> show it.
    /// </summary>
    public sealed class RopeModule : IFeatureModule
    {
        public string Id => "rope";
        public int Order => 46;

        public void Register(ModuleRegistrar r) => Ropes.Register(r);

        public void Initialize()
        {
            Game.Root.gameObject.AddComponent<RopeRenderer>();
            Game.Root.gameObject.AddComponent<RopeHud>();
            PlayerMotor.Tethers = Ropes.TetherFor;
            EconomyHud.TeammatePrompt = RopeInteraction.Prompt;
            EconomyHud.TeammateInteract = RopeInteraction.Interact;
            NetSession.ManagerCreated += OnManagerCreated;
            NetSession.SessionEnded += Ropes.Detach;
        }

        public void Shutdown()
        {
            NetSession.ManagerCreated -= OnManagerCreated;
            NetSession.SessionEnded -= Ropes.Detach;
            PlayerMotor.Tethers = null;
            EconomyHud.TeammatePrompt = null;
            EconomyHud.TeammateInteract = null;
            Ropes.Detach();
        }

        private static void OnManagerCreated(NetworkManager m) => Ropes.Attach(m);
    }
}
