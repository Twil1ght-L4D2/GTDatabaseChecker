using System.Collections.Generic;
using Photon.Pun;
using Photon.Realtime;
using UnityEngine;

namespace GtDatabaseChecker
{
    /// <summary>
    /// Standalone halo for players listed in playerlist.json: a thin fixed
    /// ring, a soft ring that pulses outward and a small diamond in the
    /// center. Each halo is three quads that share three runtime materials
    /// (ring, pulse, diamond), and one reused MaterialPropertyBlock sets the
    /// color. The actor-to-VRRig map is only rebuilt when the roster changes
    /// or a cached rig disappears.
    /// </summary>
    internal static class FlaggedHalo
    {
        public static bool Enabled = true;

        const float headOffsetY = 0.55f;
        const float rootOffsetY = 2.05f;
        const float rigRefreshIntervalSeconds = 1f;

        // Quad scales: scale 1 shows the full halo texture.
        const float RingScale = 0.80f;
        const float PulseMinScale = 0.82f;
        const float PulseMaxScale = 1.34f;
        const float DiamondScale = 0.26f;
        const float PulseSeconds = 1.8f;
        const float LayerZOffset = 0.004f;

        sealed class Halo
        {
            public GameObject? Root;
            public Renderer? RingRenderer;
            public Renderer? PulseRenderer;
            public Renderer? DiamondRenderer;
            public VRRig? Rig;
            public Transform? Anchor;
            public Vector3 Offset;
            public float Phase;
        }

        static readonly Dictionary<int, Halo> halos = new Dictionary<int, Halo>();
        static readonly Dictionary<int, VRRig> rigsByActor = new Dictionary<int, VRRig>();
        static readonly List<int> removeScratch = new List<int>();

        static Texture2D? _ringTexture;
        static Texture2D? _pulseTexture;
        static Texture2D? _diamondTexture;
        static Material? _ringMaterial;
        static Material? _pulseMaterial;
        static Material? _diamondMaterial;
        static MaterialPropertyBlock? _haloMpb;
        static Transform? _viewer;
        static int lastRosterSignature = int.MinValue;
        static float nextRigRefreshTime;

        public static void Update()
        {
            if (!Enabled || !PhotonNetwork.InRoom)
            {
                if (halos.Count > 0)
                    DestroyAll();
                return;
            }

            if (_viewer == null && Camera.main != null)
                _viewer = Camera.main.transform;

            var players = PlayerListCache.GetPlayers();

            RefreshRigsIfNeeded();

            for (var i = 0; i < players.Length; i++)
            {
                var player = players[i];
                if (player == null || player.IsLocal || !FlaggedDatabase.TryGetEntry(player, out _))
                    continue;

                UpdateHalo(player);
            }

            RemoveMissingHalos(players);
        }

        static void RefreshRigsIfNeeded()
        {
            var signature = ComputeRosterSignature(out var remoteCount);
            var now = Time.time;

            if (signature != lastRosterSignature)
            {
                lastRosterSignature = signature;
                RefreshRigs();
                nextRigRefreshTime = now + rigRefreshIntervalSeconds;
                return;
            }

            if (now >= nextRigRefreshTime)
            {
                nextRigRefreshTime = now + rigRefreshIntervalSeconds;
                if (rigsByActor.Count < remoteCount || AnyCachedRigMissing())
                {
                    RefreshRigs();
                }
            }
        }

        static int ComputeRosterSignature(out int remoteCount)
        {
            remoteCount = 0;
            var players = PlayerListCache.GetPlayers();
            var count = players != null ? players.Length : 0;
            var signature = count * 1000003;

            if (players == null)
                return signature;

            for (var i = 0; i < players.Length; i++)
            {
                var player = players[i];
                if (player == null)
                    continue;

                signature ^= player.ActorNumber;
                if (!player.IsLocal)
                    remoteCount++;
            }

            return signature;
        }

        static void RefreshRigs()
        {
            rigsByActor.Clear();

            var rigs = UnityEngine.Object.FindObjectsByType<VRRig>(FindObjectsSortMode.None);
            if (rigs == null)
                return;

            foreach (var rig in rigs)
            {
                if (rig == null)
                    continue;

                var player = rig.Creator?.GetPlayerRef();
                if (player == null || player.IsLocal || string.IsNullOrEmpty(player.UserId))
                    continue;

                rigsByActor[player.ActorNumber] = rig;
            }
        }

        static bool AnyCachedRigMissing()
        {
            foreach (var pair in rigsByActor)
            {
                if (pair.Value == null)
                    return true;
            }
            return false;
        }

        static void UpdateHalo(Player player)
        {
            var actorNumber = player.ActorNumber;
            if (!halos.TryGetValue(actorNumber, out var halo) || halo.Root == null)
            {
                halo = CreateHalo(actorNumber);
                halos[actorNumber] = halo;
            }

            if (NeedsAnchor(halo, actorNumber))
            {
                halo.Rig = null;
                halo.Anchor = null;

                if (rigsByActor.TryGetValue(actorNumber, out var rig) && rig != null)
                {
                    halo.Rig = rig;
                    var head = FindHeadTransform(rig);
                    if (head != null)
                    {
                        halo.Anchor = head;
                        halo.Offset = new Vector3(0f, headOffsetY, 0f);
                    }
                    else
                    {
                        halo.Anchor = rig.transform;
                        halo.Offset = new Vector3(0f, rootOffsetY, 0f);
                    }
                }
            }

            if (halo.Anchor == null || halo.Root == null
                || halo.RingRenderer == null || halo.PulseRenderer == null || halo.DiamondRenderer == null)
            {
                if (halo.Root != null && halo.Root.activeSelf)
                    halo.Root.SetActive(false);
                return;
            }

            if (!halo.Root.activeSelf)
                halo.Root.SetActive(true);

            var position = halo.Anchor.position + halo.Offset;
            halo.Root.transform.position = position;

            if (_viewer != null)
            {
                halo.Root.transform.rotation = Quaternion.LookRotation(position - _viewer.position, Vector3.up);
            }

            if (_haloMpb == null)
                _haloMpb = new MaterialPropertyBlock();

            var color = FlaggedDatabase.TryGetEntry(player, out var entry) ? entry.Color : Color.white;
            // Lighten a little so dark flag colors still read as a glow in VR.
            color = Color.Lerp(color, Color.white, 0.25f);

            var breathe = 0.5f + 0.5f * Mathf.Sin(Time.time * 3f + actorNumber);

            // Thin fixed ring, slightly breathing.
            var ringColor = color;
            ringColor.a = 0.72f + 0.12f * breathe;
            ApplyHaloColor(halo.RingRenderer, ringColor);

            // Soft ring that grows outward and fades, looping every PulseSeconds.
            var pulseT = Mathf.Repeat(Time.time / PulseSeconds + halo.Phase, 1f);
            var eased = 1f - Mathf.Pow(1f - pulseT, 2f);
            var pulseScale = Mathf.Lerp(PulseMinScale, PulseMaxScale, eased);
            halo.PulseRenderer.transform.localScale = new Vector3(pulseScale, pulseScale, 1f);
            var pulseColor = color;
            pulseColor.a = 0.55f * (1f - pulseT) * Mathf.Clamp01(pulseT * 8f);
            ApplyHaloColor(halo.PulseRenderer, pulseColor);

            // Small steady diamond in the center.
            var diamondColor = Color.Lerp(color, Color.white, 0.15f);
            diamondColor.a = 0.82f + 0.18f * breathe;
            ApplyHaloColor(halo.DiamondRenderer, diamondColor);
        }

        static void ApplyHaloColor(Renderer renderer, Color color)
        {
            _haloMpb!.SetColor("_Color", color);
            _haloMpb.SetColor("_BaseColor", color);
            renderer.SetPropertyBlock(_haloMpb);
        }

        static bool NeedsAnchor(Halo halo, int actorNumber)
        {
            if (halo.Anchor == null || !halo.Anchor.gameObject.activeInHierarchy)
                return true;

            return rigsByActor.TryGetValue(actorNumber, out var rig) && rig != null && rig != halo.Rig;
        }

        static Halo CreateHalo(int actorNumber)
        {
            var root = new GameObject("Flagged Halo " + actorNumber);
            root.SetActive(false);

            var pulse = CreateHaloQuad("Pulse", root.transform, GetPulseMaterial(), 0f, PulseMinScale);
            var ring = CreateHaloQuad("Ring", root.transform, GetRingMaterial(), LayerZOffset, RingScale);
            var diamond = CreateHaloQuad("Diamond", root.transform, GetDiamondMaterial(), LayerZOffset * 2f, DiamondScale);

            return new Halo
            {
                Root = root,
                PulseRenderer = pulse,
                RingRenderer = ring,
                DiamondRenderer = diamond,
                Phase = actorNumber * 0.37f % PulseSeconds
            };
        }

        static Renderer CreateHaloQuad(string name, Transform parent, Material material, float zOffset, float scale)
        {
            var quad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            quad.name = name;
            quad.layer = LayerMask.NameToLayer("Ignore Raycast");

            var collider = quad.GetComponent<Collider>();
            if (collider != null)
            {
                GameObject.Destroy(collider);
            }

            var renderer = quad.GetComponent<Renderer>();
            renderer.sharedMaterial = material;

            quad.transform.SetParent(parent, false);
            quad.transform.localPosition = new Vector3(0f, 0f, zOffset);
            quad.transform.localRotation = Quaternion.identity;
            quad.transform.localScale = new Vector3(scale, scale, 1f);
            return renderer;
        }

        static void RemoveMissingHalos(Player[] players)
        {
            removeScratch.Clear();
            foreach (var pair in halos)
            {
                var found = false;
                for (var i = 0; i < players.Length; i++)
                {
                    var player = players[i];
                    if (player != null && player.ActorNumber == pair.Key && !player.IsLocal && FlaggedDatabase.TryGetEntry(player, out _))
                    {
                        found = true;
                        break;
                    }
                }

                if (!found)
                    removeScratch.Add(pair.Key);
            }

            for (var i = 0; i < removeScratch.Count; i++)
            {
                var actorNumber = removeScratch[i];
                if (halos.TryGetValue(actorNumber, out var halo) && halo.Root != null)
                {
                    GameObject.Destroy(halo.Root);
                }
                halos.Remove(actorNumber);
            }
        }

        public static void DestroyAll()
        {
            foreach (var halo in halos.Values)
            {
                if (halo.Root != null)
                {
                    GameObject.Destroy(halo.Root);
                }
            }
            halos.Clear();
            removeScratch.Clear();
            rigsByActor.Clear();
            _viewer = null;
            lastRosterSignature = int.MinValue;
        }

        static Transform? FindHeadTransform(VRRig rig)
        {
            foreach (var child in rig.GetComponentsInChildren<Transform>(false))
            {
                var lowerName = child.name.ToLowerInvariant();
                if (lowerName.Contains("head") && !lowerName.Contains("headset"))
                {
                    return child;
                }
            }

            return null;
        }

        // Soft ring used by the outward pulse.
        static Texture2D GetPulseTexture()
        {
            if (_pulseTexture != null)
                return _pulseTexture;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "DatabaseChecker Halo Pulse";
            var pixels = new Color32[size * size];
            var center = (size - 1) * 0.5f;
            const float radius = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / radius;
                    // Soft ring: bright at r = 0.66, fading out on both sides.
                    float ring = Mathf.Clamp01(1f - Mathf.Abs(r - 0.66f) / 0.26f);
                    byte alpha = (byte)Mathf.Clamp(255f * ring * ring, 0f, 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _pulseTexture = tex;
            return tex;
        }

        // Thin crisp ring used by the fixed inner ring.
        static Texture2D GetRingTexture()
        {
            if (_ringTexture != null)
                return _ringTexture;

            const int size = 128;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "DatabaseChecker Halo Ring";
            var pixels = new Color32[size * size];
            var center = (size - 1) * 0.5f;
            const float radius = size * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x - center;
                    float dy = y - center;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) / radius;
                    // Ring around r = 0.70, about 3 pixels wide with a soft edge.
                    float edge = Mathf.Clamp01((0.025f - Mathf.Abs(r - 0.70f)) * radius + 0.5f);
                    byte alpha = (byte)Mathf.Clamp(255f * edge, 0f, 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _ringTexture = tex;
            return tex;
        }

        // Small filled diamond shown in the center of the rings.
        static Texture2D GetDiamondTexture()
        {
            if (_diamondTexture != null)
                return _diamondTexture;

            const int size = 64;
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.name = "DatabaseChecker Halo Diamond";
            var pixels = new Color32[size * size];
            var half = (size - 1) * 0.5f;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float u = Mathf.Abs((x - half) / half);
                    float v = Mathf.Abs((y - half) / half);
                    // Filled diamond: |u| + |v| < 0.70, with a soft edge.
                    float edge = Mathf.Clamp01((0.70f - (u + v)) * half * 0.35f);
                    byte alpha = (byte)Mathf.Clamp(255f * edge, 0f, 255f);
                    pixels[y * size + x] = new Color32(255, 255, 255, alpha);
                }
            }

            tex.SetPixels32(pixels);
            tex.Apply(false, true);
            _diamondTexture = tex;
            return tex;
        }

        static Material GetPulseMaterial()
        {
            if (_pulseMaterial == null)
                _pulseMaterial = CreateHaloMaterial(GetPulseTexture());
            return _pulseMaterial;
        }

        static Material GetRingMaterial()
        {
            if (_ringMaterial == null)
                _ringMaterial = CreateHaloMaterial(GetRingTexture());
            return _ringMaterial;
        }

        static Material GetDiamondMaterial()
        {
            if (_diamondMaterial == null)
                _diamondMaterial = CreateHaloMaterial(GetDiamondTexture());
            return _diamondMaterial;
        }

        static Material CreateHaloMaterial(Texture2D texture)
        {
            var shader = Shader.Find("Unlit/Transparent") ?? Shader.Find("Sprites/Default") ?? Shader.Find("GorillaTag/UberShader");
            var material = new Material(shader);
            material.mainTexture = texture;
            if (material.HasProperty("_Cull"))
            {
                material.SetInt("_Cull", 0);
            }
            return material;
        }
    }
}
