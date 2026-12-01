using System.Collections.Generic;
using ImagineQuest.Gameplay.PracticeGames;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ImagineQuest.Gameplay
{
    public sealed partial class BlacksmithRoomBootstrap
    {
        private CinderQuayQuestions raidQuestions;
        private GameObject cryptSealGate, cryptVaultGate;
        private Transform cryptRelic;
        private readonly List<CryptLoot> cryptLoot = new List<CryptLoot>();
        private readonly RaycastHit[] cryptSightHits = new RaycastHit[16];
        private readonly List<CryptSwitch> cryptSwitches = new List<CryptSwitch>();
        private readonly Dictionary<string, GameObject> cryptModels = new Dictionary<string, GameObject>();
        private Material cryptStone, cryptGold;
        private int cryptOrder, cryptGoldEarned, cryptXpEarned;
        private bool cryptFirstOpen, cryptSecondOpen, cryptCleared;
        private bool cryptRelicClaimed;
        private float cryptFeedbackUntil;
        private string cryptFeedback;
        private static readonly int[] SealOrder = { 1, 2, 0 };
        private static readonly string[] SealNames = { "Flame", "Anchor", "Moon" };
        // Interaction tolerances: students found the original 0.28 m reticle / 2.15 m reach too fiddly.
        private const float CryptReach = 2.6f, CryptAimTolerance = .42f;
        private const float PracticeClueDelay = 20f, PracticeClueRepeat = 40f;

        // Hidden placeholder modal shared by the portal lessons and practice games (see WorkshopPortalQuest).
        private GameObject practiceModal;
        private PracticeGameModalLink practiceModalLink;
        private float practiceSealLinger, practiceVaultLinger;

        private sealed class CryptSwitch
        {
            public Transform Model;
            public TMP_Text Label;
            public int Value;
            public bool IsVault;
        }

        private sealed class CryptLoot
        {
            public Transform Lid;
            public string Name;
            public int Gold, Xp, Healing;
            public bool Claimed;
        }

        private void InitializeCryptPalette()
        {
            if (cryptStone != null) return;
            cryptStone = Surface(Color.white);
            cryptStone.mainTexture = Resources.Load<Texture2D>("TideCrypt/dungeon_texture");
            cryptGold = Glow(new Color(1, .63f, .23f), .9f);
        }

        private void BuildTideCrypt(Material oak)
        {
            raidQuestions = QuestSession.Instance?.CinderQuayQuestions ?? CinderQuayQuestions.Defaults();
            bladeTrial.Configure(raidQuestions);
            InitializeCryptPalette();
            var footprint = new HashSet<Vector2Int>();
            AddSpan(0, 0, 0);                 // Entry tunnel
            AddSpan(1, -1, 1);                // Seal gallery
            AddSpan(2, 0, 0);
            AddSpan(3, -2, 2); AddSpan(4, -2, 2); AddSpan(5, -2, 2); // Grand Ossuary
            AddSpan(6, 0, 0);
            AddSpan(7, -1, 1);                // Gatehouse
            AddSpan(8, -2, 2); AddSpan(9, -3, 3); AddSpan(10, -3, 3); // Drowned Court
            AddSpan(11, -3, -1); AddSpan(11, 0, 3);
            AddSpan(12, -2, 2);              // Reliquary
            AddSpan(13, -1, 1);

            foreach (var cell in footprint)
            {
                var centre = new Vector3(cell.x * 4, 0, -7 - cell.y * 4);
                CryptModel("floor_tile_large", centre, 0);
                float ceiling = cell.y >= 8 ? 7f : cell.y >= 3 && cell.y <= 5 ? 6f : 4f;
                CryptModel("floor_tile_large", centre + Vector3.up * (ceiling - .06f), 0).Rotate(0, 0, 180, Space.Self);
                CryptSolid("Crypt floor", centre + Vector3.down * .095f, new Vector3(4, .19f, 4));
                Border(new Vector2Int(-1, 0), Vector3.left, 90);
                Border(new Vector2Int(1, 0), Vector3.right, 90);
                if (cell.y != 0) Border(new Vector2Int(0, -1), Vector3.forward, 0);
                Border(new Vector2Int(0, 1), Vector3.back, 0);
                void Border(Vector2Int adjacent, Vector3 direction, float yaw)
                {
                    if (footprint.Contains(cell + adjacent)) return;
                    var edge = centre + direction * 2;
                    var wall = CryptModel((cell.x + cell.y) % 3 == 0 ? "wall_cracked" : "wall", edge, yaw);
                    wall.localScale = new Vector3(1, ceiling / 4, 1);
                    CryptSolid("Crypt wall", edge + Vector3.up * (ceiling / 2),
                        yaw == 0 ? new Vector3(4.03f, ceiling, .66f) : new Vector3(.66f, ceiling, 4.03f));
                    // Pair fixtures along the side walls, leaving the fighting floor clear.
                    if (adjacent.x != 0 && cell.y % 2 == 1)
                        Torch(edge - direction * .34f + Vector3.up * 2.15f,
                            Quaternion.LookRotation(-direction).eulerAngles.y);
                }
            }

            void AddSpan(int row, int left, int right)
            {
                for (int x = left; x <= right; x++) footprint.Add(new Vector2Int(x, row));
            }

            raidGate = Block("Forge storm shutter", new Vector3(0, 1.25f, -5.15f), new Vector3(2.2f, 2.5f, .19f), oak);
            shutterRest = raidGate.transform.position;
            shutterCollider = raidGate.GetComponent<Collider>();
            shutterCollider.enabled = false;
            raidGate.SetActive(false);
            cryptSealGate = CryptArch(-13f);
            cryptVaultGate = CryptArch(-29f);
            BuildSealGalleryPaintings();
            // Frame the seal doorway with a matching pair, clear of the rune switches.
            foreach (float side in new[] { -1f, 1f })
                CryptCandleStand(new Vector3(side * 1.75f, 0f, -12.05f), 0f);
            for (int i = 0; i < 3; i++)
            {
                AddSwitch(new Vector3(-3.5f + i * 3.5f, 0, -11.6f), i, false);
                AddSwitch(new Vector3((i - 1) * 1.5f, 0, -27.25f), i, true);
            }
            WorldLabel("Seal inscription", "ANCHOR  /  MOON  /  FLAME", new Vector3(0, 2.8f, -12.55f),
                new Vector2(390, 50), 24, Gold, true);
            var vaultQuestion = WorldLabel("Vault inscription", raidQuestions.Items[3].Prompt, new Vector3(-3.4f, 2.35f, -28.55f),
                new Vector2(300, 49), 28, Gold, true);
            FitQuestionText(vaultQuestion, 12f);

            foreach (float z in new[] { -20f, -25f, -39f, -44f, -49f, -54f })
                foreach (int sign in new[] { -1, 1 })
                {
                    var p = new Vector3(sign * 4.7f, 0, z);
                    float height = z > -29 ? 6 : 7;
                    CryptModel("pillar_decorated", p, 0).localScale = new Vector3(.78f, height / 4, .78f);
                    CryptSolid("Ancient pier", p + Vector3.up * (height / 2), new Vector3(1.3f, height, 1.3f));
                    CryptModel("banner_patternA_red", new Vector3(sign * 5.28f, 0, z - .2f), sign * -90);
                }

            CryptModel("chest_gold", new Vector3(0, 0, -58.1f), 0);
            cryptRelic = CryptModel("chest_gold_lid", new Vector3(0, 0, -58.1f), 0);
            CryptSolid("Relic chest", new Vector3(0, .37f, -58.1f), new Vector3(1.5f, .74f, 1.15f));
            AddCryptCache("Salt-stained cache", new Vector3(-7.9f, 0, -20.3f), 15, 20, 0);
            AddCryptCache("Quartermaster's chest", new Vector3(7.8f, 0, -25.2f), 24, 30, 28);
            AddCryptCache("Smuggler's stash", new Vector3(-10.8f, 0, -44.3f), 35, 45, 28);
            AddCryptCache("Drowned captain's chest", new Vector3(11.1f, 0, -49.6f), 48, 55, 20);
            CryptCandleStand(new Vector3(-2.15f, 0, -58.0f), 30);
            CryptCandleStand(new Vector3(2.15f, 0, -58.0f), -30);
            DressPirateHall();
            // The escape room's hidden doorways: teaching and practice portals (WorkshopPortalQuest.cs).
            BuildPortalQuest();
            ResetCrypt();
        }

        private void BuildSealGalleryPaintings()
        {
            AddCryptPainting(new Vector3(-2.65f, 2.05f, -12.36f), 0, 0f);
            AddCryptPainting(new Vector3(2.65f, 2.05f, -12.36f), 1, 0f);
        }

        private void AddCryptPainting(Vector3 center, int i, float yaw)
        {
            var artwork = Resources.Load<Texture2D>("TideCrypt/SealGalleryPaintings");
            if (artwork == null) return;
            var oak = Surface(new Color(.17f, .085f, .045f));
            var brass = Surface(new Color(.62f, .40f, .16f), .45f);
            var frame = new GameObject(i == 0 ? "Moonrise ship painting" : "Lighthouse painting").transform;
            frame.SetParent(transform, false);
            var paint = Surface(Color.white);
            paint.mainTexture = artwork;
            paint.mainTextureScale = new Vector2(.5f, 1f);
            paint.mainTextureOffset = new Vector2(i * .5f, 0f);
            paint.SetFloat("_Smoothness", .05f);

            var canvas = new Mesh { name = "Crypt portrait canvas" };
            canvas.vertices = new[] { new Vector3(-.51f, -.70f, 0f), new Vector3(.51f, -.70f, 0f),
                new Vector3(-.51f, .70f, 0f), new Vector3(.51f, .70f, 0f) };
            canvas.uv = new[] { Vector2.zero, Vector2.right, Vector2.up, Vector2.one };
            canvas.triangles = new[] { 0, 1, 2, 2, 1, 3 };
            canvas.RecalculateNormals();
            canvas.RecalculateBounds();
            meshes.Add(canvas);
            var panel = new GameObject("Painted canvas", typeof(MeshFilter), typeof(MeshRenderer));
            panel.transform.SetParent(frame, false);
            panel.transform.position = center + Vector3.forward * .06f;
            panel.GetComponent<MeshFilter>().sharedMesh = canvas;
            panel.GetComponent<MeshRenderer>().sharedMaterial = paint;

            FramePiece("Oak backing", Vector3.zero, new Vector3(1.25f, 1.64f, .10f), oak);
            foreach (float side in new[] { -1f, 1f })
            {
                FramePiece("Oak frame side", new Vector3(side * .58f, 0f, .09f), new Vector3(.14f, 1.64f, .12f), oak);
                FramePiece("Oak frame end", new Vector3(0f, side * .75f, .09f), new Vector3(1.10f, .14f, .12f), oak);
                FramePiece("Brass inner side", new Vector3(side * .52f, 0f, .105f), new Vector3(.022f, 1.40f, .025f), brass);
                FramePiece("Brass inner end", new Vector3(0f, side * .70f, .105f), new Vector3(1.06f, .022f, .025f), brass);
            }

            void FramePiece(string label, Vector3 offset, Vector3 size, Material finish)
            {
                Decor(label, PrimitiveType.Cube, center + offset, size, finish).SetParent(frame, true);
            }
            frame.RotateAround(center, Vector3.up, yaw);
        }

        private void DressPirateHall()
        {
            var oak = Surface(new Color(.25f, .14f, .075f));
            var iron = Surface(new Color(.12f, .14f, .16f), .4f);
            var parchment = Surface(new Color(.68f, .54f, .33f));
            foreach (int side in new[] { -1, 1 })
            {
                // Use the outer walls for furnishings, leaving the pillars and combat lane open.
                float x = side * 8.85f;
                var table = new Vector3(x, 0f, -22.6f);
                Furnishing("Captain's chart table", table + Vector3.up * .91f, new Vector3(1.10f, .16f, 2.35f), oak);
                foreach (float dx in new[] { -.40f, .40f })
                    foreach (float dz in new[] { -.96f, .96f })
                        Furnishing("Chart table leg", table + new Vector3(dx, .43f, dz), new Vector3(.14f, .86f, .14f), oak);
                CryptSolid("Chart table support", table + Vector3.up * .49f, new Vector3(1.10f, .98f, 2.35f));
                var chart = table + new Vector3(0f, 1.002f, 0f);
                Furnishing("Navigation chart", chart, new Vector3(.76f, .012f, 1.30f), parchment);
                for (int route = 0; route < 3; route++)
                {
                    var line = Furnishing("Chart route", chart + new Vector3((route - 1) * .17f, .009f, 0f),
                        new Vector3(.012f, .004f, .86f), iron);
                    line.Rotate(0f, (route - 1) * 18f, 0f);
                }
                var compass = Decor("Chart compass", PrimitiveType.Cylinder, table + new Vector3(0f, 1.02f, .84f),
                    new Vector3(.19f, .025f, .19f), cryptGold);
                compass.rotation = Quaternion.identity;
                Supply("barrel_small", new Vector3(side * 9f, 0f, -18.2f), .9f);
                Supply("barrel_small", new Vector3(side * 8.1f, 0f, -18.2f), .9f);
                Supply("crates_stacked", new Vector3(side * 8.8f, 0f, -26.7f), .72f);
                foreach (float z in new[] { -21.2f, -24.5f })
                {
                    AddCryptPainting(new Vector3(side * 9.36f, 2.65f, z), side < 0 ? 0 : 1, side < 0 ? 90f : -90f);
                }
            }

            void Supply(string model, Vector3 position, float scale)
            {
                var prop = CryptModel(model, position, 0f, scale);
                var bounds = ForgeBounds(prop);
                CryptSolid("Pirate supply support", bounds.center, bounds.size);
            }

            Transform Furnishing(string name, Vector3 position, Vector3 size, Material finish)
            {
                return Decor(name, PrimitiveType.Cube, position, size, finish);
            }
        }

        private void AddCryptCache(string name, Vector3 p, int gold, int xp, int healing)
        {
            CryptModel("chest_gold", p, 0, .79f);
            var lid = CryptModel("chest_gold_lid", p, 0, .79f);
            WorldLabel("Cache name", name, p + Vector3.up * 1.44f, new Vector2(285, 40), 19, Gold, true);
            if (p.z < -29f) CryptCandleStand(p + new Vector3(.88f, 0, -.30f), -25);
            CryptSolid(name + " body", p + Vector3.up * .29f, new Vector3(1.15f, .58f, .85f));
            cryptLoot.Add(new CryptLoot { Lid = lid, Name = name, Gold = gold, Xp = xp, Healing = healing });
        }

        private void CryptCandleStand(Vector3 floor, float yaw)
        {
            // Wall torches placed out in open rooms looked suspended in midair.
            // Match actual renderer bounds so candles sit on the plinth, even
            // when an imported mesh has an off-centre pivot.
            var stand = CryptModel("pillar_decorated", floor, yaw, .25f);
            stand.name = "Grounded crypt candle stand";
            var support = ForgeBounds(stand);
            stand.position += Vector3.up * (floor.y - .01f - support.min.y);
            support = ForgeBounds(stand);
            var at = new Vector3(support.center.x, support.max.y, support.center.z);
            var candles = CryptModel("candle_triple", at, yaw, .74f);
            candles.position += Vector3.up * (support.max.y - .012f - ForgeBounds(candles).min.y);
            candles.SetParent(stand, true);
            var light = Lamp("Crypt candlelight", at + Vector3.up * .38f, new Color(1, .66f, .34f), 4.1f, 6.6f);
            light.transform.SetParent(stand, true);
        }

        private GameObject CryptArch(float z)
        {
            CryptModel("wall_doorway", new Vector3(0, 0, z), 0);
            CryptSolid("Door jamb left", new Vector3(-1.51f, 2, z), new Vector3(1.02f, 4, .75f));
            CryptSolid("Door jamb right", new Vector3(1.51f, 2, z), new Vector3(1.02f, 4, .75f));
            CryptSolid("Door lintel", new Vector3(0, 3.63f, z), new Vector3(2, .74f, .75f));
            var gate = CryptModel("wall_doorway_door", new Vector3(0, 0, z), 0);
            var box = gate.gameObject.AddComponent<BoxCollider>();
            box.center = Vector3.up * 1.38f;
            box.size = new Vector3(2.05f, 2.77f, .44f);
            return gate.gameObject;
        }

        private void AddSwitch(Vector3 p, int value, bool vault)
        {
            var model = CryptModel("pillar_decorated", p, value * 90, .18f);
            var seal = Decor("Brass rune switch", PrimitiveType.Cylinder, p + Vector3.up * .735f,
                new Vector3(.23f, .021f, .23f), cryptGold);
            seal.SetParent(model, true);
            CryptSolid("Rune switch base", p + Vector3.up * .32f, new Vector3(.37f, .64f, .33f));
            var label = WorldLabel("Crypt seal", vault ? raidQuestions.Items[3].Options[value] : SealNames[value], p + Vector3.up * 1f,
                new Vector2(vault ? 240 : 200, vault ? 66 : 42), vault ? 32 : 23, Gold, true);
            if (vault) FitQuestionText(label, 14f);
            cryptSwitches.Add(new CryptSwitch { Model = model, Label = label, Value = value, IsVault = vault });
        }

        private static void FitQuestionText(TMP_Text text, float minimumSize)
        {
            text.richText = false;
            text.fontSizeMax = text.fontSize;
            text.fontSizeMin = minimumSize;
            text.enableAutoSizing = true;
            text.textWrappingMode = TextWrappingModes.Normal;
        }

        private void Torch(Vector3 p, float yaw, Transform parent = null)
        {
            var torch = CryptModel("torch_mounted", p, yaw, parent: parent);
            // The torch bowl projects out from its wall mount in local forward.
            var flame = torch.TransformPoint(new Vector3(0, .38f, .29f));
            Decor("Torch ember", PrimitiveType.Sphere, flame,
                new Vector3(.09f, .19f, .09f), cryptGold).SetParent(torch, true);
            var lamp = Lamp("Amber torch", flame + torch.forward * .08f, new Color(1, .62f, .30f), 3.2f, 7f);
            lamp.transform.SetParent(torch, true);
        }

        private Transform CryptModel(string name, Vector3 position, float yaw, float scale = 1, Transform parent = null)
        {
            if (!cryptModels.TryGetValue(name, out var asset))
                cryptModels[name] = asset = Resources.Load<GameObject>("TideCrypt/" + name);
            if (asset == null) throw new System.InvalidOperationException("Missing Tide Crypt model: " + name);
            var model = Instantiate(asset, transform);
            model.name = "Crypt " + name;
            model.transform.SetPositionAndRotation(position, Quaternion.Euler(0, yaw, 0));
            model.transform.localScale = Vector3.one * scale;
            foreach (var renderer in model.GetComponentsInChildren<Renderer>())
                renderer.sharedMaterial = cryptStone;
            if (parent != null) model.transform.SetParent(parent, true);
            return model.transform;
        }

        private void CryptSolid(string title, Vector3 position, Vector3 size)
        {
            var solid = new GameObject(title, typeof(BoxCollider));
            solid.transform.SetParent(transform, false);
            solid.transform.position = position;
            solid.GetComponent<BoxCollider>().size = size;
        }

        private void ResetCrypt()
        {
            if (cryptSealGate == null) return;
            cryptOrder = 0;
            cryptFirstOpen = cryptSecondOpen = cryptCleared = cryptRelicClaimed = false;
            // Portal keys and their rewards are kept across a full restart; everything else starts over.
            cryptGoldEarned = portalQuestBankedGold;
            cryptXpEarned = portalQuestBankedXp;
            cryptFeedbackUntil = 0;
            cryptSealGate.SetActive(true);
            cryptVaultGate.SetActive(true);
            cryptRelic.localRotation = Quaternion.identity;
            foreach (var chest in cryptLoot)
            {
                chest.Claimed = false;
                chest.Lid.localRotation = Quaternion.identity;
            }
            foreach (var seal in cryptSwitches) seal.Label.color = Gold;
            practiceSealLinger = practiceVaultLinger = 0f;
        }

        private bool CryptWaveReady(int wave)
        {
            float z = player.transform.position.z;
            return wave == 1 ? cryptFirstOpen && z < -17f : cryptSecondOpen && z < -37f;
        }

        /// <summary>True while a crypt interactable is in reach, so Space interacts instead of jumping.</summary>
        private bool cryptInteractInReach;

        private void UpdateCryptInteraction(Keyboard keys)
        {
            cryptInteractInReach = false;
            if (Time.time < cryptFeedbackUntil) { prompt.text = cryptFeedback; return; }
            prompt.text = "";
            bool pressed = keys != null && !GameSettingsOverlay.BlocksInput &&
                           (keys.eKey.wasPressedThisFrame || keys.spaceKey.wasPressedThisFrame);
            if (cryptCleared && !cryptRelicClaimed && CryptInReach(cryptRelic.position + Vector3.up * .85f))
            {
                cryptInteractInReach = true;
                prompt.text = "[E / SPACE]  Claim the Tidekeeper";
                if (pressed)
                {
                    cryptRelicClaimed = true;
                    cryptRelic.Rotate(-45, 0, 0, Space.Self);
                    ProceduralSfx.Play(effectsAudio, Sfx.Chest);
                    cryptGoldEarned += 75;
                    cryptXpEarned += 100;
                    raidEffects.Burst(RaidCue.Forge, cryptRelic.position + Vector3.up * .8f, Vector3.up);
                    UpdateRaidHud();
                    // Celebrate first; the result card then leads to the portal home.
                    StartCoroutine(PortalQuestCelebrate());
                }
                return;
            }
            for (int i = 0; i < cryptLoot.Count; i++)
            {
                var chest = cryptLoot[i];
                if (chest.Claimed || !CryptInReach(chest.Lid.position + Vector3.up * .81f)) continue;
                cryptInteractInReach = true;
                prompt.text = "[E / SPACE]  " + chest.Name;
                if (pressed) CollectCryptLoot(i);
                return;
            }
            foreach (var seal in cryptSwitches)
            {
                if (seal.IsVault ? cryptSecondOpen : cryptFirstOpen) continue;
                if (!CryptInReach(seal.Model.position + Vector3.up * .73f)) continue;
                cryptInteractInReach = true;
                bool asleep = seal.IsVault ? !portalQuestMagicKey : !portalQuestMysteryKey;
                prompt.text = asleep ? "LOCKED  •  " + CryptRuneLockReason(seal.IsVault) : "[E / SPACE]  " + seal.Label.text;
                if (pressed) TryCryptSeal(seal.Value, seal.IsVault);
                AppendBramClue();
                return;
            }
            AppendBramClue();
        }

        private void CollectCryptLoot(int index)
        {
            var chest = cryptLoot[index];
            if (chest.Claimed) return;
            chest.Claimed = true;
            chest.Lid.Rotate(-42, 0, 0, Space.Self);
            ProceduralSfx.Play(effectsAudio, Sfx.Chest);
            cryptGoldEarned += chest.Gold;
            cryptXpEarned += chest.Xp;
            raidCombat.RecoverHealth(chest.Healing);
            raidEffects.Burst(RaidCue.Forge, chest.Lid.position + Vector3.up * .7f, Vector3.up, false);
            effectsAudio.PlayOneShot(keySound, .4f);
            CryptFeedback($"+{chest.Gold} gold   •   +{chest.Xp} XP");
        }

        private bool CryptInReach(Vector3 target)
        {
            var ray = target - view.position;
            float depth = Vector3.Dot(view.forward, ray);
            // Use a reticle target rather than a wide forward cone, but forgiving enough for young players.
            if (depth <= .08f || ray.sqrMagnitude > CryptReach * CryptReach ||
                (ray - view.forward * depth).sqrMagnitude > CryptAimTolerance * CryptAimTolerance) return false;
            int count = Physics.RaycastNonAlloc(view.position, ray.normalized, cryptSightHits, ray.magnitude - .025f,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
            if (count == cryptSightHits.Length) return false;
            for (int i = 0; i < count; i++)
                if (cryptSightHits[i].collider != null && !cryptSightHits[i].transform.IsChildOf(player.transform))
                    return false;
            return true;
        }

        private void TryCryptSeal(int value, bool vault)
        {
            if (value < 0 || value >= 3 || (vault ? cryptSecondOpen : cryptFirstOpen)) return;
            if (!vault && !portalQuestMysteryKey)
            {
                effectsAudio.PlayOneShot(errorSound, .3f);
                CryptFeedback("The runes are asleep. " + CryptRuneLockReason(false), 2f);
                return;
            }
            if (vault && (raidCombat.Wave != 1 || raidCombat.Remaining != 0))
            {
                CryptFeedback("Clear the burial hall first.");
                return;
            }
            if (vault && !portalQuestMagicKey)
            {
                effectsAudio.PlayOneShot(errorSound, .3f);
                CryptFeedback("The vault is sealed. " + CryptRuneLockReason(true), 2.2f);
                return;
            }
            if (vault ? value != raidQuestions.Items[3].CorrectOption : value != SealOrder[cryptOrder])
            {
                if (!vault)
                {
                    cryptOrder = 0;
                    foreach (var seal in cryptSwitches) if (!seal.IsVault) seal.Label.color = Gold;
                }
                effectsAudio.PlayOneShot(errorSound, .35f);
                CryptFeedback(vault ? "The seal stays shut." : "The runes reset.");
                return;
            }
            if (vault) practiceVaultLinger = 0f; else practiceSealLinger = 0f; // progress resets Bram's clue timer
            var selected = cryptSwitches.Find(seal => seal.IsVault == vault && seal.Value == value);
            selected.Label.color = Teal;
            raidEffects.Burst(RaidCue.Forge, selected.Model.position + Vector3.up * .65f, Vector3.up);
            if (vault)
            {
                cryptSecondOpen = true;
                cryptVaultGate.SetActive(false);
                ProceduralSfx.Play(effectsAudio, Sfx.StoneDoor);
                CryptFeedback("The vault opens.");
            }
            else if (++cryptOrder == SealOrder.Length)
            {
                cryptFirstOpen = true;
                cryptSealGate.SetActive(false);
                ProceduralSfx.Play(effectsAudio, Sfx.StoneDoor);
                CryptFeedback("The seal opens.");
            }
        }

        /// <summary>Which portal key a sleeping rune is waiting for.</summary>
        private string CryptRuneLockReason(bool vault)
        {
            if (!vault) return "Find this gallery's hidden portal and earn its key!";
            return !portalQuestCryptLessonKey ? "Learn in the teaching portal to the left of the vault door first!"
                : "Earn the Vault Key from the magic-word portal to the right of the door!";
        }

        private void CryptFeedback(string message, float seconds = .75f)
        {
            cryptFeedback = message;
            cryptFeedbackUntil = Time.time + seconds;
        }

        // ---------- Bram's clues ----------

        /// <summary>
        /// Bram (the guide NPC) chimes in when a student lingers at a riddle for a while without progress.
        /// The first clue nudges; after a longer wait the seal clue spells out the order.
        /// </summary>
        private void AppendBramClue()
        {
            var p = player.transform.position;
            bool atSeal = !cryptFirstOpen && p.z < -7.5f && p.z > -13.3f && Mathf.Abs(p.x) < 6.5f;
            bool atVault = cryptFirstOpen && !cryptSecondOpen && raidCombat.Wave == 1 && raidCombat.Remaining == 0 &&
                           p.z < -24f && p.z > -29.3f && Mathf.Abs(p.x) < 10.5f;
            practiceSealLinger = atSeal ? practiceSealLinger + Time.deltaTime : 0f;
            practiceVaultLinger = atVault ? practiceVaultLinger + Time.deltaTime : 0f;
            string clue = null;
            if (atSeal && !portalQuestMysteryKey)
            {
                if (practiceSealLinger > PracticeClueRepeat)
                    clue = "Bram: \"Turn around! The portal shimmers on the wall to the right of the tunnel you came through.\"";
                else if (practiceSealLinger > PracticeClueDelay)
                    clue = "Bram: \"Psst! These runes are asleep. Look for a tiny sparkle of light: that's a hidden portal!\"";
            }
            else if (atVault && !portalQuestMagicKey)
            {
                if (practiceVaultLinger > PracticeClueDelay)
                    clue = !portalQuestCryptLessonKey
                        ? "Bram: \"See the teaching portal to the left of the vault door? Walk into it to learn the next secret.\""
                        : "Bram: \"The magic-word portal is to the right of the vault door. Its key opens the vault!\"";
            }
            else if (practiceSealLinger > PracticeClueRepeat)
            {
                var order = new string[SealOrder.Length];
                for (int i = 0; i < SealOrder.Length; i++) order[i] = SealNames[SealOrder[i]].ToUpperInvariant();
                clue = "Bram: \"Read the words above the door from left to right: press " + string.Join(", then ", order) + ".\"";
            }
            else if (practiceSealLinger > PracticeClueDelay)
                clue = "Bram: \"Psst! The words carved above the door tell you which runes to press, and in what order.\"";
            else if (practiceVaultLinger > PracticeClueRepeat)
                clue = "Bram: \"Work out the question on the vault wall step by step, then press E on the rune with that answer.\"";
            else if (practiceVaultLinger > PracticeClueDelay)
                clue = "Bram: \"The vault wants an answer, not a guess. Read the question carved on the wall beside the door.\"";
            if (clue == null) return;
            ShowHudClue(clue); // Bram's own speech toast above the prompt (the prompt stays one line)
        }
    }
}
