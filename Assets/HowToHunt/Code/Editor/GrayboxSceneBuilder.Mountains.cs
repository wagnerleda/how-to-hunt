using System.Collections.Generic;
using HowToHunt.Core;
using HowToHunt.Economy;
using HowToHunt.Sim.Collision;
using UnityEditor;
using UnityEngine;

namespace HowToHunt.Editor
{
    /// <summary>
    /// The fourth level, the Mountains (owner, 2026-11-29): a ~920 m square of snowy foothills with one enormous peak in
    /// the middle (300 m round at its foot, 380 m high), all under a snowstorm that closes the view in. The lower slopes
    /// can be walked; above, the faces are too steep (you slide, or surf), and ropes run up the north face from ledge to
    /// ledge to the top. The summit is flattened into a round arena (the boss fight comes later): mostly ice you slide
    /// on, with a few patches of dark rock where you can stand still, ringed by rocks. Storm Camp at the foot of the
    /// route (Inga's trading post x3, Pema at the fire, a totem). Animals: snow hares, ptarmigans, snow foxes, mountain
    /// goats on the lower slopes and grey wolf packs far from camp. Deterministic, with its own random sequence.
    /// </summary>
    public static partial class GrayboxSceneBuilder
    {
        private const float MHalf = 460f, MCorner = 70f, MBand = 40f, MountainCell = 6f;
        private const float PeakRadius = 300f, SummitRadius = 42f, PeakHeight = 380f, PeakSteepness = 1.35f;
        private const float MountainLandingHalfWidth = 16f;
        private const double MountainExpectedSale = 420;
        private const float MountainPriceMultiplier = 3f;
        private const int RopeLegs = 10;
        private const float RopeZig = 4f, RopeAbove = 0.9f, RopePiece = 3f, RopeVolumeWidth = 4.5f, RopeVolumeThickness = 6f, RopeVolumeLift = 1.2f;
        private const float StormFog = 150f;
        private const float RopeFootNormalY = 0.86f, RopeFootSpare = 3f; // walking in, the ropes start 3 m before the snow gets steeper than ~30 degrees
        private const float JunctionSize = 6f;   // the roomy climbing volume where two ropes meet
        private const float LedgeAside = 5.4f; // a ledge's centre from the rope, sideways (clear of the rope's climbing volume)
        private static readonly Color StormFogColor = new Color(0.8f, 0.84f, 0.9f, 1f);

        // The map hangs off the end of the route: its north edge is just past the last ramp. Properties, not fields:
        // the route's arrays live in another file and C# doesn't order static fields across partial files.
        private static float MMaxZ => MtnRouteEnd.z - 2f;
        private static float MMinZ => MMaxZ - 2f * MHalf;
        private static float MMinX => MountainRouteX - MHalf;
        private static float MMaxX => MountainRouteX + MHalf;
        private static Vector3 PeakCenter => new Vector3(MountainRouteX, MountainY, MMaxZ - MHalf);
        private static float SummitY => MountainY + PeakHeight;
        private static Vector3 StormCamp => new Vector3(MountainRouteX - 40f, MountainY, MMaxZ - 60f);

        private static float OutsideMountains(float x, float z)
        {
            Vector3 c = PeakCenter;
            float h = MHalf - MCorner;
            float dx = Mathf.Abs(x - c.x) - h, dz = Mathf.Abs(z - c.z) - h;
            float outside = new Vector2(Mathf.Max(dx, 0f), Mathf.Max(dz, 0f)).magnitude;
            return outside + Mathf.Min(Mathf.Max(dx, dz), 0f) - MCorner + MBand;
        }

        /// <summary>Where the ground is made flat: the camp, and the landing strip through the north edge.</summary>
        private static float MountainFlat(float x, float z)
        {
            Vector3 camp = StormCamp;
            float c = 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(((new Vector2(x, z) - new Vector2(camp.x, camp.z)).magnitude - 16f) / 12f));
            float dx = Mathf.Abs(x - MountainRouteX);
            float landing = z > MMaxZ - 40f
                ? (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((dx - (MountainLandingHalfWidth - 4f)) / 8f))) * (1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((MMaxZ - 30f - z) / 12f)))
                : 0f;
            return Mathf.Max(c, landing);
        }

        /// <summary>
        /// The peak's height above the floor at a distance from its centre: flat on top, then a slope that steepens toward
        /// the top ((1 - t)^1.35: walkable at the foot, 60 degrees and more near the summit). A slow wobble with the angle
        /// makes ridges and gullies instead of a perfect cone.
        /// </summary>
        private static float PeakRise(float x, float z)
        {
            Vector3 c = PeakCenter;
            float dx = x - c.x, dz = z - c.z;
            float r = Mathf.Sqrt(dx * dx + dz * dz);
            if (r <= SummitRadius) return PeakHeight;
            float angle = Mathf.Atan2(dx, dz);
            float wobble = 1f + 0.05f * Mathf.Sin(angle * 5f + 0.7f) + 0.03f * Mathf.Sin(angle * 11f + 2.1f);
            float t = Mathf.Clamp01((r * wobble - SummitRadius) / (PeakRadius - SummitRadius));
            float rise = PeakHeight * Mathf.Pow(1f - t, PeakSteepness);
            rise += (1f - t) * t * 18f * Noise(x, z, 30f, 17.7f); // rock ribs on the faces, none at the top or the foot
            float crest = Mathf.Clamp01((r - SummitRadius) / 6f); // a rounded lip round the flat top
            return Mathf.Lerp(PeakHeight, Mathf.Min(rise, PeakHeight), crest);
        }

        private static float MountainHeight(float x, float z)
        {
            float hills = 3f * Noise(x, z, 70f, 41.3f) + 1.2f * Noise(x, z, 22f, 6.6f) + 2f;
            float edge = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(OutsideMountains(x, z) / MBand));
            float ridge = edge * (34f + 12f * Noise(x, z, 40f, 3.3f));
            float ground = Mathf.Lerp(hills + ridge, 0f, MountainFlat(x, z));
            return MountainY + Mathf.Max(ground, PeakRise(x, z));
        }

        private static Color MountainGroundColor(float x, float z, float y, float up)
        {
            var snow = new Color(0.93f, 0.95f, 0.98f);
            var blue = new Color(0.82f, 0.87f, 0.94f);
            var rock = new Color(0.42f, 0.42f, 0.45f);
            var darkRock = new Color(0.3f, 0.3f, 0.33f);
            var ice = new Color(0.72f, 0.86f, 0.94f);
            Color c = Color.Lerp(snow, blue, Mathf.Clamp01(0.5f + 0.5f * Noise(x, z, 26f, 8.8f)));
            float h = y - MountainY;
            if (up < 0.72f)
            {
                // Bare rock where the slope is too steep to hold snow, banded dark and light.
                Color band = Mathf.Repeat(h, 9f) < 3f ? darkRock : rock;
                c = Color.Lerp(c, band, Mathf.Clamp01((0.72f - up) * 6f));
            }
            if (h > PeakHeight - 0.5f) c = Color.Lerp(c, ice, 0.6f); // the icy top
            float j = 0.03f * Noise(x * 7.1f, z * 7.1f, 1f, 9.5f);
            return new Color(c.r + j, c.g + j, c.b + j);
        }

        private static SimTerrain BuildMountainTerrain(Transform root)
        {
            float minX = MMinX - 3f, maxX = MMaxX + 3f, minZ = MMinZ - 3f, maxZ = MMaxZ + 3f;
            int nx = Mathf.CeilToInt((maxX - minX) / MountainCell) + 1, nz = Mathf.CeilToInt((maxZ - minZ) / MountainCell) + 1;
            var heights = new float[nx * nz];
            for (int z = 0; z < nz; z++)
                for (int x = 0; x < nx; x++)
                    heights[z * nx + x] = MountainHeight(minX + x * MountainCell, minZ + z * MountainCell);

            var go = new GameObject("Mountain Terrain", typeof(MeshFilter), typeof(MeshRenderer));
            go.transform.SetParent(root, false);
            SimTerrain terrain = go.AddComponent<SimTerrain>();
            terrain.Configure(minX, minZ, MountainCell, nx, nz, heights);

            var verts = new List<Vector3>();
            var colors = new List<Color>();
            var tris = new List<int>();
            var field = terrain.Field;
            for (int z = 0; z < nz - 1; z++)
                for (int x = 0; x < nx - 1; x++)
                {
                    Vector3 v00 = field.Vertex(x, z).ToUnity(), v10 = field.Vertex(x + 1, z).ToUnity();
                    Vector3 v01 = field.Vertex(x, z + 1).ToUnity(), v11 = field.Vertex(x + 1, z + 1).ToUnity();
                    AddTri(verts, colors, tris, v00, v01, v11, MountainGroundColor);
                    AddTri(verts, colors, tris, v00, v11, v10, MountainGroundColor);
                }
            var mesh = new Mesh { name = "Mountain Terrain", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetColors(colors);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            SaveGeneratedMesh(mesh, "MountainTerrain");
            go.GetComponent<MeshFilter>().sharedMesh = mesh;
            go.GetComponent<MeshRenderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(GeneratedAssets.ResourcesDir + "/FX/M_Terrain.mat");
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.ContributeGI);
            return terrain;
        }

        // --- the map ------------------------------------------------------------------------------------------------

        private static void BuildMountains(Transform level, Transform zones, Transform signs)
        {
            Transform root = Group(level, "The Mountains");
            Transform props = Group(root, "Props");
            var rng = new System.Random(20261129);
            SimTerrain previous = _terrain;
            _terrain = BuildMountainTerrain(root);
            _terrain.Surface = SurfaceFlags.Snow; // you glide on it (crouched, or where it is steep)

            BuildMountainBoundary(root, rng);
            BuildStormCamp(root, props, zones, signs);
            BuildRopes(root, signs, rng);
            BuildSummit(root, rng);
            BuildMountainScatter(root, props, rng);
            BuildMountainFauna(root, props, rng);

            // The snowstorm: snow round the camera anywhere over the map, the summit included.
            var area = new Bounds(new Vector3(PeakCenter.x, (MountainY - 20f + SummitY + 80f) * 0.5f, PeakCenter.z),
                new Vector3(2f * MHalf + 40f, SummitY + 80f - (MountainY - 20f), 2f * MHalf + 40f));
            root.gameObject.AddComponent<Snowfall>().Configure(area, 1400f, new Vector2(4.5f, -2f));
            _terrain = previous;
        }

        /// <summary>Snowy rock ridges all round, open at the north landing; cliffs under the north edge.</summary>
        private static void BuildMountainBoundary(Transform root, System.Random rng)
        {
            Transform walls = Group(root, "Mountain Rim (collision)");
            const int segments = 160;
            var ring = new List<Vector3>();
            for (int i = 0; i < segments; i++) ring.Add(MountainRingPoint(i / (float)segments, 6f));
            float capTop = MountainY + 70f;
            for (int i = 0; i < segments; i++)
            {
                Vector3 a = ring[i], b = ring[(i + 1) % segments];
                if ((a.z + b.z) * 0.5f < MMaxZ - MBand - 10f)
                {
                    RockWall(walls, $"Rim {i}", a, b, GroundY, capTop, rng, "Cliff", "CliffDark");
                    continue;
                }
                SplitAtOpeningX(a, b, MountainRouteX, MountainLandingHalfWidth, out _, out _, Pieces);
                for (int k = 0; k < Pieces.Count; k += 2) RockWall(walls, $"Rim {i}.{k / 2}", Pieces[k], Pieces[k + 1], GroundY, capTop, rng, "Cliff", "CliffDark");
            }
            // The landing strip's sides, from the ring out to the edge where the ramps end.
            float ringZ = MMaxZ - MBand - 20f;
            for (int k = 0; k < 120; k++) if (OutsideMountains(MountainRouteX, ringZ) < 6f) ringZ += 0.5f;
            for (int s = -1; s <= 1; s += 2)
            {
                float x = MountainRouteX + s * (MountainLandingHalfWidth + 1f);
                RockWall(walls, $"Landing Side {(s < 0 ? "W" : "E")}", new Vector3(x, 0f, ringZ), new Vector3(x, 0f, MMaxZ + 2f), GroundY, capTop, rng, "Cliff", "CliffDark");
            }
            float north = MMaxZ + 3f, floorY = MountainY - 40f;
            CliffFace(root, "Mountain Cliff North W", MMinX - 20f, MountainRouteX - MountainLandingHalfWidth, north, north + 4f, floorY, MountainY + 30f, "CliffDark");
            CliffFace(root, "Mountain Cliff North E", MountainRouteX + MountainLandingHalfWidth, MMaxX + 20f, north, north + 4f, floorY, MountainY + 30f, "CliffDark");
            CliffFace(root, "Mountain Cliff Landing", MountainRouteX - MountainLandingHalfWidth, MountainRouteX + MountainLandingHalfWidth, north, north + 4f, floorY, MountainY - 0.3f, "CliffDark");
        }

        private static Vector3 MountainRingPoint(float t, float outward)
        {
            Vector3 c = PeakCenter;
            float angle = t * Mathf.PI * 2f;
            var dir = new Vector2(Mathf.Sin(angle), Mathf.Cos(angle));
            float lo = 0f, hi = 800f;
            for (int k = 0; k < 48; k++)
            {
                float mid = (lo + hi) * 0.5f;
                if (OutsideMountains(c.x + dir.x * mid, c.z + dir.y * mid) < outward) lo = mid; else hi = mid;
            }
            return new Vector3(c.x + dir.x * lo, 0f, c.z + dir.y * lo);
        }

        private static void BuildStormCamp(Transform root, Transform props, Transform zones, Transform signs)
        {
            Transform camp = Group(root, "Storm Camp");
            Vector3 c = OnGround(StormCamp);
            var rng = new System.Random(1129);

            ZoneAt(zones, "Mountain Landing", new Vector3(MountainRouteX, MountainY + 1f, MMaxZ - 14f), new Vector3(20f, 2f, 14f), ZoneKind.Checkpoint, 180f);
            Sign(signs, "THE MOUNTAINS\n<size=55%>Storm Camp is just to the west - the peak is south, in the storm</size>", new Vector3(MountainRouteX + 12f, MountainY + 3.6f, MMaxZ - 22f), 0f, 1.3f);

            Prop(camp, "campfire_stones", c + new Vector3(0f, 0f, 0f), 3f, rng, collide: false, yaw: 0f);
            Prop(camp, "campfire_logs", c + new Vector3(0f, 0f, 0f), 3f, rng, collide: false, yaw: 30f);
            Campfire(camp, c + new Vector3(0f, 0.25f, 0f));
            Prop(camp, "log", c + new Vector3(-2.7f, 0f, 0.4f), 3f, rng, collide: false, yaw: 90f);
            Prop(camp, "log", c + new Vector3(2.7f, 0f, -0.4f), 3f, rng, collide: false, yaw: 90f);
            NpcAbout(camp, "npc.climber", c + new Vector3(-2.3f, 0f, 0f), 90f);
            Prop(camp, "tent_detailedOpen", c + new Vector3(-9f, 0f, -7f), 4f, rng, collide: true, yaw: 30f);
            Prop(camp, "tent_detailedOpen", c + new Vector3(-11f, 0f, 4f), 4f, rng, collide: true, yaw: 110f);
            Prop(camp, "tent_smallOpen", c + new Vector3(7f, 0f, 8f), 4f, rng, collide: true, yaw: 220f);
            Prop(camp, "log_stack", c + new Vector3(10f, 0f, -6f), 3f, rng, collide: true, yaw: 0f);
            Station(camp, signs, CampStationKind.Sell, "Storm Camp Trading Post", "STORM CAMP TRADING POST\n<size=55%>mountain prices x3</size>",
                c + new Vector3(8f, 0f, -1f), 90f, "npc.mountain_trader", MountainExpectedSale, MountainPriceMultiplier);
            Station(camp, signs, CampStationKind.Shop, "Storm Camp Outfitter", "OUTFITTER\n<size=55%>snowshoes for the ice and the slopes</size>",
                c + new Vector3(-8f, 0f, -1f), 270f);
            BuildTotem(camp, GeneratedContent.RegionMountains, c + new Vector3(-6f, 0f, 10f), 180f);

            // The movement lab's test pad (the lab is the test zone: every map has a pad there).
            Transform arrival = Marker(zones, "Mountain Arrival", c + new Vector3(0f, 0.1f, -6f), 0f);
            var labPad = new Vector3(-2.5f, 0.1f, -6.5f);
            Visual(root.parent, "Pad Mountains (lab)", labPad + new Vector3(0f, 0.02f, 0f), new Vector3(2.2f, 0.04f, 2.2f), "Pad");
            Zone(zones, "Teleport Mountains (lab)", labPad + new Vector3(0f, 1f, 0f), new Vector3(1.6f, 2f, 1.6f), ZoneKind.Teleport, arrival);
            Sign(signs, "MOUNTAINS\n<size=55%>test pad</size>", labPad + new Vector3(0f, 2.4f, 0f), 0f, 0.9f);
            Sign(signs, "STORM CAMP\n<size=55%>keep near the fire - the wolves come close in the storm</size>", c + new Vector3(0f, 4f, -12f), 0f, 1.3f);
        }

        // --- the ropes ------------------------------------------------------------------------------------------------

        /// <summary>The rope route's ledges, from the foot of the steep part to the summit's lip, zigzagging up the north face.</summary>
        private static Vector3 RopeLedge(int k)
        {
            Vector3 c = PeakCenter;
            float startR = RopeFootRadius(); // the foot of the ropes: gentle enough to walk up to without gliding
            float f = k / (float)RopeLegs;
            float r = Mathf.Lerp(startR, SummitRadius - 3f, f);
            float zig = k == RopeLegs ? 0f : (k % 2 == 0 ? -RopeZig : RopeZig) * (1f - 0.4f * f);
            float angle = zig * Mathf.Deg2Rad; // 0 = north, toward the camp
            float x = c.x + Mathf.Sin(angle) * r, z = c.z + Mathf.Cos(angle) * r;
            return new Vector3(x, MountainHeight(x, z), z);
        }


        /// <summary>
        /// Where the ropes start (owner, 2026-11-29: you couldn't reach the first rope, the steep snow glided you away):
        /// walking in from the foothills along the first rope's line, a few metres before the snow gets steeper than
        /// RopeFootNormalY (~30 degrees, gentler than the auto-glide's ~35), so you can always walk up to it.
        /// </summary>
        private static float RopeFootRadius()
        {
            Vector3 c = PeakCenter;
            float angle = -RopeZig * Mathf.Deg2Rad;
            // Walk in from the foothills; the first snow too steep to stand on is just past the foot (keep a few metres back).
            for (float r = PeakRadius + 30f; r > SummitRadius; r -= 1f)
                if (SlopeNormalY(c.x + Mathf.Sin(angle) * r, c.z + Mathf.Cos(angle) * r) < RopeFootNormalY) return r + RopeFootSpare;
            return PeakRadius;
        }

        /// <summary>The up component of the ground's normal at a point (1 = flat), from the height function.</summary>
        private static float SlopeNormalY(float x, float z)
        {
            const float e = 1.5f;
            float dx = (MountainHeight(x + e, z) - MountainHeight(x - e, z)) / (2f * e);
            float dz = (MountainHeight(x, z + e) - MountainHeight(x, z - e)) / (2f * e);
            return 1f / Mathf.Sqrt(1f + dx * dx + dz * dz);
        }
        private static void BuildRopes(Transform root, Transform signs, System.Random rng)
        {
            Transform ropes = Group(root, "Ropes");
            Transform volumes = Group(ropes, "Rope Volumes (climb)");
            Vector3 foot = RopeLedge(0);
            Sign(signs, "THE ROPES\n<size=55%>look up the rope and push forward to climb - crouch slides down, jump lets go</size>",
                foot + new Vector3(4f, 3.2f, 4f), 180f, 1.1f);
            for (int k = 0; k < RopeLegs; k++)
            {
                Vector3 a = RopeLedge(k), b = RopeLedge(k + 1);
                if (k > 0)
                {
                    RopeLedgeSlab(ropes, $"Ledge {k}", a, RopeLedge(k - 1), b);
                    JunctionVolume(volumes, $"Junction {k} (climb)", a);
                }
                Post(ropes, $"Stake {k}", a);
                // The rope follows the face: short pieces just above the rock, each with its climbing volume.
                float flat = new Vector2(b.x - a.x, b.z - a.z).magnitude;
                int pieces = Mathf.Max(2, Mathf.CeilToInt(flat / RopePiece));
                Vector3 prev = RopePoint(a, b, 0f);
                for (int j = 1; j <= pieces; j++)
                {
                    Vector3 next = RopePoint(a, b, j / (float)pieces);
                    RopePieceAt(ropes, volumes, $"Rope {k + 1}.{j}", prev, next);
                    prev = next;
                }
            }
            Post(ropes, "Stake Top", RopeLedge(RopeLegs));
        }

        private static Vector3 RopePoint(Vector3 a, Vector3 b, float t)
        {
            float x = Mathf.Lerp(a.x, b.x, t), z = Mathf.Lerp(a.z, b.z, t);
            return new Vector3(x, MountainHeight(x, z) + RopeAbove, z);
        }

        private static void RopePieceAt(Transform ropes, Transform volumes, string name, Vector3 from, Vector3 to)
        {
            Vector3 d = to - from;
            float len = d.magnitude;
            if (len < 0.01f) return;
            Quaternion rot = Quaternion.LookRotation(d / len, Vector3.up);
            Vector3 mid = (from + to) * 0.5f;
            GameObject rope = GameObject.CreatePrimitive(PrimitiveType.Cube);
            rope.name = name;
            Object.DestroyImmediate(rope.GetComponent<Collider>());
            rope.transform.SetParent(ropes, false);
            rope.transform.SetPositionAndRotation(mid, rot);
            rope.transform.localScale = new Vector3(0.07f, 0.07f, len + 0.1f);
            rope.GetComponent<MeshRenderer>().sharedMaterial = Palette.Get("Rope");
            GameObjectUtility.SetStaticEditorFlags(rope, StaticEditorFlags.BatchingStatic);
            // The volume you climb in: wider than the rope, reaching into the rock and a little out from it.
            GameObject vol = GameObject.CreatePrimitive(PrimitiveType.Cube);
            vol.name = name + " (climb)";
            Object.DestroyImmediate(vol.GetComponent<Collider>());
            vol.transform.SetParent(volumes, false);
            vol.transform.SetPositionAndRotation(mid + rot * new Vector3(0f, RopeVolumeLift, 0f), rot);
            vol.transform.localScale = new Vector3(RopeVolumeWidth, RopeVolumeThickness, len + 0.8f);
            vol.GetComponent<MeshRenderer>().enabled = false;
            SimBrush brush = vol.AddComponent<SimBrush>();
            brush.Shape = SimBrush.ShapeKind.Box;
            brush.Surface = SurfaceFlags.Climb;
        }

        /// <summary>
        /// A rock ledge beside a rope junction (never on the rope's path: climbing into its underside would stop you):
        /// strafe off the rope onto it to rest, strafe back on to go on.
        /// </summary>
        private static void RopeLedgeSlab(Transform ropes, string name, Vector3 at, Vector3 below, Vector3 above)
        {
            Vector3 c = PeakCenter;
            float outAngle = Mathf.Atan2(at.x - c.x, at.z - c.z);
            var tangent = new Vector3(Mathf.Cos(outAngle), 0f, -Mathf.Sin(outAngle));
            // The ropes zigzag: both leave the junction toward the same side, so the ledge goes on the other side (outside the turn).
            float side = Vector3.Dot(at - (below + above) * 0.5f, tangent) >= 0f ? 1f : -1f;
            Vector3 p = at + tangent * (side * LedgeAside);
            float top = MountainHeight(p.x, p.z) + 0.15f;
            Box(ropes, name, new Vector3(p.x, top - 1.7f, p.z), new Vector3(4f, 3.4f, 4.5f), "CliffDark", outAngle * Mathf.Rad2Deg);
        }

        /// <summary>
        /// Where two ropes meet the route turns sharply (it zigzags): a roomy climbing volume round the turn, so the
        /// momentum of one rope doesn't carry you out of reach before the next catches you.
        /// </summary>
        private static void JunctionVolume(Transform volumes, string name, Vector3 at)
        {
            Vector3 c = PeakCenter;
            float outAngle = Mathf.Atan2(at.x - c.x, at.z - c.z) * Mathf.Rad2Deg;
            GameObject vol = GameObject.CreatePrimitive(PrimitiveType.Cube);
            vol.name = name;
            Object.DestroyImmediate(vol.GetComponent<Collider>());
            vol.transform.SetParent(volumes, false);
            vol.transform.SetPositionAndRotation(at + new Vector3(0f, RopeAbove, 0f), Quaternion.Euler(0f, outAngle, 0f));
            vol.transform.localScale = new Vector3(JunctionSize, JunctionSize, JunctionSize);
            vol.GetComponent<MeshRenderer>().enabled = false;
            SimBrush brush = vol.AddComponent<SimBrush>();
            brush.Shape = SimBrush.ShapeKind.Box;
            brush.Surface = SurfaceFlags.Climb;
        }

        private static void Post(Transform ropes, string name, Vector3 at) =>
            Visual(ropes, name, at + new Vector3(0f, 0.6f, 0f), new Vector3(0.18f, 1.4f, 0.18f), "Wood");

        // --- the summit ---------------------------------------------------------------------------------------------

        /// <summary>
        /// The flat top, the future boss arena: ice tiles you slide on, a few scarce patches of dark rock where you can stand
        /// still, and nothing round the lip: you glide off it and down the mountain.
        /// </summary>
        private static void BuildSummit(Transform root, System.Random rng)
        {
            Transform summit = Group(root, "Summit Arena");
            Vector3 c = PeakCenter;
            const float tile = 6f, inner = SummitRadius - 3f;
            var patches = new List<Vector4>(); // x, z, radius
            for (int i = 0; i < 7; i++)
            {
                Vector3 p = Disc(rng, inner - 8f);
                patches.Add(new Vector4(c.x + p.x, c.z + p.z, Range(rng, 3.5f, 5.5f), 0f));
            }
            for (float x = -inner; x <= inner; x += tile)
                for (float z = -inner; z <= inner; z += tile)
                {
                    if (x * x + z * z > inner * inner) continue;
                    float wx = c.x + x, wz = c.z + z;
                    bool rock = false;
                    foreach (Vector4 p in patches)
                        if ((new Vector2(wx - p.x, wz - p.y)).magnitude < p.z) { rock = true; break; }
                    GameObject slab = Box(summit, rock ? "Rock Patch" : "Ice", new Vector3(wx, SummitY + 0.06f - 0.2f, wz), new Vector3(tile + 0.02f, 0.4f, tile + 0.02f), rock ? "CliffDark" : "Ice");
                    if (!rock) slab.GetComponent<SimBrush>().Surface = SurfaceFlags.Ice;
                }

            // No wall round the lip (owner, 2026-11-29): you can glide off the top and all the way down.
        }

        // --- trees, rocks, animals ----------------------------------------------------------------------------------

        private static bool InFoothills(Vector3 p, float clearance)
        {
            float r = new Vector2(p.x - PeakCenter.x, p.z - PeakCenter.z).magnitude;
            return r > PeakRadius + 10f + clearance && OutsideMountains(p.x, p.z) < -clearance - 4f && MountainFlat(p.x, p.z) < 0.05f;
        }

        private static Vector3 FoothillPoint(System.Random rng, float clearance)
        {
            for (int tries = 0; tries < 200; tries++)
            {
                var p = new Vector3(Range(rng, MMinX, MMaxX), 0f, Range(rng, MMinZ, MMaxZ));
                if (InFoothills(p, clearance)) return OnGround(p);
            }
            return OnGround(StormCamp + new Vector3(30f, 0f, -30f));
        }

        /// <summary>A point in the foothill ring at this compass angle (degrees, 0 = north) and distance from the peak's foot.</summary>
        private static Vector3 FoothillAt(float degrees, float beyondFoot)
        {
            float a = degrees * Mathf.Deg2Rad, r = PeakRadius + beyondFoot;
            return OnGround(new Vector3(PeakCenter.x + Mathf.Sin(a) * r, 0f, PeakCenter.z + Mathf.Cos(a) * r));
        }

        private static void BuildMountainScatter(Transform root, Transform props, System.Random rng)
        {
            var go = new GameObject("Scatter (instanced)");
            go.transform.SetParent(root, false);
            ScatterRenderer scatter = go.AddComponent<ScatterRenderer>();
            Material terrainMat = AssetDatabase.LoadAssetAtPath<Material>(GeneratedAssets.ResourcesDir + "/FX/M_Terrain.mat");
            Mesh[] pines = { PineMesh(0, 5, 2.4f, 1.0f, 0.8f, "SnowPine"), PineMesh(1, 6, 2.0f, 1.25f, 0.8f, "SnowPine"), PineMesh(2, 4, 2.8f, 0.85f, 0.8f, "SnowPine") };
            var lists = new List<Matrix4x4>[pines.Length];
            for (int k = 0; k < pines.Length; k++) lists[k] = new List<Matrix4x4>();
            Transform trunks = Group(props, "Pine Trunks (collision)");
            // Stands of snowy pines through the foothills; each blocks (an invisible trunk).
            for (int stand = 0; stand < 70; stand++)
            {
                Vector3 c = FoothillPoint(rng, 12f);
                int n = 4 + rng.Next(8);
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = c + Disc(rng, 10f);
                    if (!InFoothills(p, 2f)) continue;
                    float s = Range(rng, 1f, 1.7f);
                    lists[rng.Next(pines.Length)].Add(Instance(p, s, rng));
                    float y = GroundY(p.x, p.z);
                    GameObject trunk = Box(trunks, "Pine Collision", new Vector3(p.x, y + 3f, p.z), new Vector3(0.5f * s, 6f, 0.5f * s), "Rock");
                    trunk.GetComponent<MeshRenderer>().enabled = false;
                }
            }
            // A dark ring of pines against the boundary ridges (no collision: the ridges stop you).
            for (int i = 0; i < 900; i++)
            {
                var p = new Vector3(Range(rng, MMinX, MMaxX), 0f, Range(rng, MMinZ, MMaxZ));
                float o = OutsideMountains(p.x, p.z);
                if (o < -MBand - 18f || o > -MBand + 4f) continue;
                if (Mathf.Abs(p.x - MountainRouteX) < MountainLandingHalfWidth + 6f && p.z > MMaxZ - 60f) continue;
                lists[rng.Next(pines.Length)].Add(Instance(p, Range(rng, 1.3f, 2f), rng));
            }
            for (int k = 0; k < pines.Length; k++)
                if (lists[k].Count > 0) scatter.SetLayer(pines[k], new[] { terrainMat }, lists[k], PineChunk, 420f, true);

            // Boulders in the snow (collide) and a few on the lower slopes.
            string[] rocks = { "rock_largeA", "rock_largeB", "rock_largeC", "rock_tallA", "stone_tallA" };
            for (int i = 0; i < 40; i++) Prop(props, rocks[rng.Next(rocks.Length)], FoothillPoint(rng, 4f), Range(rng, 3f, 6f), rng, collide: true);
        }

        private static void BuildMountainFauna(Transform root, Transform props, System.Random rng)
        {
            // Hares and ptarmigans in the open snow, snow foxes near the trees, all round the peak but not at camp.
            float[] hareAt = { 60f, 140f, 220f, 300f };
            for (int i = 0; i < hareAt.Length; i++)
                Spawner(root, $"Snow Hares {i + 1}", "prey.snow_hare", FoothillAt(hareAt[i], 60f) + new Vector3(0f, 0.2f, 0f), 3, 12f, 30f);
            float[] birdAt = { 100f, 180f, 260f, 330f };
            for (int i = 0; i < birdAt.Length; i++)
            {
                Vector3 c = FoothillAt(birdAt[i], 100f);
                Prop(props, "rock_smallA", c + Ring(rng, 2f, 4f), 3f, rng, collide: false);
                Spawner(root, $"Ptarmigans {i + 1}", "prey.ptarmigan", c + new Vector3(0f, 0.2f, 0f), 3, 7f, 30f);
            }
            float[] foxAt = { 40f, 160f, 280f };
            for (int i = 0; i < foxAt.Length; i++)
                Spawner(root, $"Snow Foxes {i + 1}", "prey.snow_fox", FoothillAt(foxAt[i], 120f) + new Vector3(0f, 0.2f, 0f), 2, 12f, 60f);
            // Goats on the lower slopes, just below where the ropes start.
            float[] goatAt = { 30f, 110f, 200f, 290f };
            for (int i = 0; i < goatAt.Length; i++)
                Spawner(root, $"Mountain Goats {i + 1}", "prey.mountain_goat", FoothillAt(goatAt[i], -22f) + new Vector3(0f, 0.3f, 0f), 2, 10f, 75f);
            // Wolf packs of three, on the far side from Storm Camp.
            float[] wolvesAt = { 130f, 180f, 235f };
            for (int i = 0; i < wolvesAt.Length; i++)
                Spawner(root, $"Wolves {i + 1}", "prey.grey_wolf", FoothillAt(wolvesAt[i], 85f) + new Vector3(0f, 0.3f, 0f), 3, 9f, 120f);
        }
    }
}
