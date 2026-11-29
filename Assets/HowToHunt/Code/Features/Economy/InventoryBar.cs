using HowToHunt.Core;
using HowToHunt.Foundation;
using HowToHunt.Hunting;
using HowToHunt.Player;
using HowToHunt.Sim.Hunting;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

namespace HowToHunt.Economy
{
    /// <summary>
    /// The inventory bar at the bottom of the screen: tools first, then prey stacks. Number keys select a slot; the
    /// selected tool is held (PlayerTools), or the selected prey is held in hand. Throw (Q) drops what you hold on a
    /// tap and throws it when held (the longer, the further, capped).
    /// E picks up the item you look at (carcasses, drops). Text and icons change only when the inventory does.
    /// </summary>
    public sealed class InventoryBar : MonoBehaviour
    {
        private const float SlotSize = 74f, Gap = 8f;
        private const float ThrowCooldown = 0.35f;

        private readonly Image[] _frames = new Image[Inventory.MaxSlots];
        private readonly RawImage[] _icons = new RawImage[Inventory.MaxSlots];
        private readonly TextMeshProUGUI[] _counts = new TextMeshProUGUI[Inventory.MaxSlots];
        private readonly TextMeshProUGUI[] _keys = new TextMeshProUGUI[Inventory.MaxSlots];
        private TextMeshProUGUI _label;
        private float _labelLife;
        private int _selected;
        private int _shownCapacity = -1;
        private float _nextThrow;
        private float _chargeStart = -1f;
        private float _eatStart = -1f;   // holding Fire to eat what is in hand (-1: not eating, -2: ate, wait for release)
        private Image _chargeBack, _chargeFill;
        private const float ChargeRing = 64f; // px: the throw gauge circle at the screen centre
        private ItemStack _heldItem;
        private PlayerTools _tools;

        private static readonly Color Frame = new Color(0.1f, 0.09f, 0.08f, 0.55f);
        private static readonly Color FrameSelected = new Color(1f, 0.85f, 0.45f, 0.85f);

        public static int Selected { get; private set; }

        private void Awake()
        {
            for (int i = 0; i < Inventory.MaxSlots; i++)
            {
                _frames[i] = Hud.Rect($"Slot {i}", new Vector2(0.5f, 0f), Vector2.zero, new Vector2(SlotSize, SlotSize), Frame);
                RectTransform frame = _frames[i].rectTransform;
                var iconGo = new GameObject("Icon", typeof(RectTransform));
                iconGo.transform.SetParent(frame, false);
                _icons[i] = iconGo.AddComponent<RawImage>();
                _icons[i].raycastTarget = false;
                var irt = (RectTransform)iconGo.transform;
                irt.anchorMin = Vector2.zero;
                irt.anchorMax = Vector2.one;
                irt.offsetMin = new Vector2(4f, 4f);
                irt.offsetMax = new Vector2(-4f, -4f);
                _counts[i] = Hud.Text("Count", new Vector2(1f, 0f), new Vector2(-6f, 4f), 20f, TextAlignmentOptions.BottomRight, Color.white);
                _counts[i].rectTransform.SetParent(frame, false);
                _counts[i].rectTransform.pivot = new Vector2(1f, 0f);
                _counts[i].rectTransform.sizeDelta = new Vector2(60f, 26f);
                _counts[i].fontStyle = FontStyles.Bold;
                _keys[i] = Hud.Text("Key", new Vector2(0f, 1f), new Vector2(5f, -3f), 15f, TextAlignmentOptions.TopLeft, new Color(1f, 1f, 1f, 0.7f));
                _keys[i].rectTransform.SetParent(frame, false);
                _keys[i].rectTransform.pivot = new Vector2(0f, 1f);
                _keys[i].rectTransform.sizeDelta = new Vector2(30f, 20f);
                _keys[i].SetText(i < 9 ? (i + 1).ToString() : string.Empty);
            }
            _label = Hud.Text("Held Label", new Vector2(0.5f, 0f), new Vector2(0f, SlotSize + 34f), 22f, TextAlignmentOptions.Center, Color.white);
            _label.rectTransform.sizeDelta = new Vector2(800f, 30f);
            // Throw charge: a thin bar above the slots while Throw is held.
            // Throw charge: a ring around the screen centre fills clockwise while Throw is held (the crosshair hides).
            Sprite ring = RingSprite();
            _chargeBack = Hud.Rect("Throw Charge", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ChargeRing, ChargeRing), new Color(0f, 0f, 0f, 0.35f));
            _chargeBack.sprite = ring;
            _chargeFill = Hud.Rect("Fill", new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(ChargeRing, ChargeRing), FrameSelected);
            _chargeFill.rectTransform.SetParent(_chargeBack.rectTransform, false);
            _chargeFill.sprite = ring;
            _chargeFill.type = Image.Type.Filled;
            _chargeFill.fillMethod = Image.FillMethod.Radial360;
            _chargeFill.fillOrigin = (int)Image.Origin360.Top;
            _chargeFill.fillClockwise = true;
            _chargeBack.raycastTarget = _chargeFill.raycastTarget = false;
            _chargeBack.gameObject.SetActive(false);
            EconomyNet.LocalChanged += OnChanged;
            Refresh();
        }

        private void OnDestroy() => EconomyNet.LocalChanged -= OnChanged;

        private void OnChanged(EconomyStateBroadcast msg) => Refresh();

        private void Refresh()
        {
            Inventory inv = EconomyNet.Local.Inventory;
            int cap = inv.Capacity;
            if (cap != _shownCapacity)
            {
                _shownCapacity = cap;
                float width = cap * SlotSize + (cap - 1) * Gap;
                for (int i = 0; i < Inventory.MaxSlots; i++)
                {
                    bool on = i < cap;
                    _frames[i].gameObject.SetActive(on);
                    if (on) _frames[i].rectTransform.anchoredPosition = new Vector2(-width * 0.5f + SlotSize * 0.5f + i * (SlotSize + Gap), 22f + SlotSize * 0.5f);
                }
            }
            for (int i = 0; i < cap; i++)
            {
                ItemStack s = inv[i];
                Texture2D icon = IconFor(s);
                _icons[i].texture = icon;
                _icons[i].enabled = icon != null;
                _counts[i].SetText(s.Kind == ItemKind.Prey && s.Count > 1 ? s.Count.ToString() : string.Empty);
            }
            Select(Mathf.Clamp(_selected, 0, cap - 1), force: true);
        }

        private static Texture2D IconFor(in ItemStack s)
        {
            if (s.IsEmpty) return null;
            if (s.Kind == ItemKind.Tool)
            {
                ToolDefinition t = ContentRegistry.Get<ToolDefinition>(new ContentId(s.Content));
                return t != null ? IconRenderer.Get(t.Viewmodel, -70f, 20f, "Hand") : null;
            }
            PreyDefinition p = ContentRegistry.Get<PreyDefinition>(new ContentId(s.Content));
            return p != null ? IconRenderer.Get(p.Visual, 140f, 18f) : null;
        }

        private void Select(int slot, bool force = false)
        {
            Inventory inv = EconomyNet.Local.Inventory;
            if (slot < 0 || slot >= inv.Capacity) return;
            ItemStack s = inv[slot];
            bool changed = slot != _selected || !s.Equals(_heldItem);
            if (!changed && !force) return;
            _frames[_selected].color = Frame;
            _selected = slot;
            Selected = slot;
            _frames[slot].color = FrameSelected;
            bool sameThing = s.Kind == _heldItem.Kind && s.Content == _heldItem.Content;
            _heldItem = s;
            if (force && sameThing && !changed) return;

            PlayerTools tools = PlayerTools.Local;
            if (tools == null) return;
            string label = string.Empty;
            if (s.Kind == ItemKind.Tool)
            {
                ToolDefinition t = ContentRegistry.Get<ToolDefinition>(new ContentId(s.Content));
                if (t != tools.Equipped || PlayerTools.HeldPrey != null) tools.SelectTool(t);
                label = t != null ? $"{t.DisplayName}  ·  {KeyBindings.DisplayName(GameAction.Throw)} tap drop, hold throw" : string.Empty;
            }
            else if (s.Kind == ItemKind.Prey)
            {
                PreyDefinition p = ContentRegistry.Get<PreyDefinition>(new ContentId(s.Content));
                if (PlayerTools.HeldPrey != p) tools.HoldPrey(p);
                string how = s.Captured ? "caught" : s.Quality == CarcassQuality.Ruined ? "ruined" : "killed";
                if (s.Cooked) how = "cooked";
                string eat = !s.Captured && EconomyNet.FoodOf(s) > 0f ? $"  ·  hold {KeyBindings.DisplayName(GameAction.Fire)} eat" : string.Empty;
                label = p != null ? $"{p.DisplayName} ({how}){eat}  ·  {KeyBindings.DisplayName(GameAction.Throw)} tap drop, hold throw" : string.Empty;
            }
            else
            {
                if (tools.Equipped != null || PlayerTools.HeldPrey != null) tools.SelectTool(null);
            }
            if (changed && !force) ShowLabel(label);
        }

        private void ShowLabel(string text)
        {
            _label.SetText(text);
            _labelLife = string.IsNullOrEmpty(text) ? 0f : 2f;
            _label.gameObject.SetActive(_labelLife > 0f);
        }

        private void Update()
        {
            if (_labelLife > 0f)
            {
                _labelLife -= Time.deltaTime;
                Color c = _label.color;
                c.a = Mathf.Clamp01(_labelLife / 0.5f);
                _label.color = c;
                if (_labelLife <= 0f) _label.gameObject.SetActive(false);
            }

            if (PlayerTools.Local != _tools)
            {
                // Our player (re)spawned: hold whatever the selected slot has.
                _tools = PlayerTools.Local;
                _heldItem = default;
                if (_tools != null) Select(_selected);
            }
            if (PlayerTools.Local == null || Game.UiHasFocus || Cursor.lockState != CursorLockMode.Locked) { if (_chargeStart >= 0f) CancelCharge(); return; }
            Keyboard kb = Keyboard.current;
            Inventory inv = EconomyNet.Local.Inventory;
            if (kb != null)
            {
                for (int i = 0; i < 9 && i < inv.Capacity; i++)
                    if (kb[Key.Digit1 + i].wasPressedThisFrame) Select(i);
            }
            Gamepad pad = Gamepad.current;
            if (pad != null && inv.Capacity > 0)
            {
                // D-pad left/right walks the hotbar (wrapping round).
                if (pad.dpad.right.wasPressedThisFrame) Select((_selected + 1) % inv.Capacity);
                if (pad.dpad.left.wasPressedThisFrame) Select((_selected - 1 + inv.Capacity) % inv.Capacity);
            }

            ItemStack held = inv[_selected];
            Camera cam = Camera.main;
            if (held.IsEmpty || cam == null) { CancelCharge(); return; }

            // Holding Fire with a carcass in hand eats it (owner, 2026-11-29): the throw gauge fills, then a bite.
            if (_chargeStart < 0f && UpdateEating(held)) return;

            // One key for everything you hold (prey, tools): tap to drop, hold to charge a throw. The charge caps at
            // sv_throw_charge seconds. Fire stays with the tool.
            bool down = KeyBindings.IsPressed(GameAction.Throw);
            if (_chargeStart < 0f)
            {
                if (down && KeyBindings.WasPressedThisFrame(GameAction.Throw) && Time.time >= _nextThrow) _chargeStart = Time.time;
                return;
            }
            float heldFor = Time.time - _chargeStart;
            float tap = EconomyNet.ThrowTapTime.Value;
            float power = Mathf.Clamp01((heldFor - tap) / EconomyNet.ThrowChargeTime.Value);
            PlayerTools.LocalThrowCharge = heldFor > tap ? Mathf.Max(power, 0.02f) : 0f;
            ShowCharge(PlayerTools.LocalThrowCharge);
            if (down) return;

            CancelCharge();
            _nextThrow = Time.time + ThrowCooldown;
            Transform ct = cam.transform;
            if (heldFor > tap)
            {
                EconomyNet.RequestThrow(_selected, ct.position, ct.forward, power);
                PlayerTools.NotifyThrow();
                Sfx.Play2D("cloth", 0.3f + 0.2f * power, Random.Range(1.1f, 1.25f));
            }
            else
            {
                EconomyNet.RequestDrop(_selected, ct.position, ct.forward);
                Sfx.Play2D("cloth", 0.3f, 0.9f);
            }
        }

        /// <summary>A soft-edged ring, drawn once (no asset).</summary>
        private static Sprite RingSprite()
        {
            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { name = "Throw Ring", wrapMode = TextureWrapMode.Clamp };
            var px = new Color32[size * size];
            float c = (size - 1) * 0.5f;
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    float d = Mathf.Sqrt((x - c) * (x - c) + (y - c) * (y - c));
                    float a = Mathf.Clamp01(1f - Mathf.Abs(d - 54f) / 6f);
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        }


        /// <summary>True while eating (the rest of the bar's input waits). Fire held for sv_eat_seconds eats one.</summary>
        private bool UpdateEating(in ItemStack held)
        {
            bool fire = KeyBindings.IsPressed(GameAction.Fire);
            if (!fire)
            {
                if (_eatStart != -1f) { _eatStart = -1f; ShowCharge(0f); }
                return false;
            }
            if (_eatStart == -2f || held.Kind != ItemKind.Prey || EconomyNet.FoodOf(held) <= 0f) return false;
            if (_eatStart < 0f)
            {
                _eatStart = Time.time;
                Sfx.Play2D("cloth", 0.3f, 1.5f);
            }
            float k = (Time.time - _eatStart) / EconomyNet.EatSeconds.Value;
            ShowCharge(Mathf.Clamp01(k));
            if (k < 1f) return true;
            EconomyNet.RequestEat(_selected);
            _eatStart = -2f;
            ShowCharge(0f);
            return true;
        }
        private void CancelCharge()
        {
            _chargeStart = -1f;
            PlayerTools.LocalThrowCharge = 0f;
            ShowCharge(0f);
        }

        private void ShowCharge(float charge)
        {
            bool show = charge > 0f;
            if (_chargeBack.gameObject.activeSelf != show) _chargeBack.gameObject.SetActive(show);
            if (show) _chargeFill.fillAmount = charge;
        }
    }
}
