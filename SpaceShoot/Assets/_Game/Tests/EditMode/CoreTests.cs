using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace GravityZero.Tests
{
    /// <summary>キーコンフィグ(重複時の入れ替えと保存)。</summary>
    public class KeyConfigTests
    {
        private KeyConfig _keys;

        [SetUp]
        public void SetUp()
        {
            _keys = new KeyConfig();
        }

        [Test]
        public void Defaults_MatchTheOriginalLayout()
        {
            Assert.AreEqual("Space", _keys.Get(GameAction.Fire));
            Assert.AreEqual("R", _keys.Get(GameAction.Sub));
            Assert.AreEqual("F", _keys.Get(GameAction.Lock));
            Assert.AreEqual("E", _keys.Get(GameAction.Boost));
            Assert.AreEqual("Q", _keys.Get(GameAction.Blink));
            Assert.AreEqual("LeftShift", _keys.Get(GameAction.ModeSwitch));
            Assert.AreEqual("H", _keys.Get(GameAction.Help));
        }

        [Test]
        public void Assign_ChangesTheKey()
        {
            _keys.Assign(GameAction.Fire, "Z");
            Assert.AreEqual("Z", _keys.Get(GameAction.Fire));
        }

        [Test]
        public void Assign_SwapsWhenKeyIsAlreadyUsed()
        {
            _keys.Assign(GameAction.Fire, "F"); // ロックオンが使っているキー
            Assert.AreEqual("F", _keys.Get(GameAction.Fire));
            Assert.AreEqual("Space", _keys.Get(GameAction.Lock), "重複したキーは入れ替わる");
        }

        [Test]
        public void Assign_IgnoresEmptyKey()
        {
            _keys.Assign(GameAction.Fire, "");
            Assert.AreEqual("Space", _keys.Get(GameAction.Fire));
        }

        [Test]
        public void AllActions_HaveUniqueKeysAfterSwaps()
        {
            _keys.Assign(GameAction.Fire, "F");
            _keys.Assign(GameAction.Boost, "Q");

            var used = new HashSet<string>();
            foreach (var action in KeyConfig.AllActions)
            {
                Assert.IsTrue(used.Add(_keys.Get(action)), "キーが重複していない: " + action);
            }
        }

        [Test]
        public void SerializeAndDeserialize_RoundTrips()
        {
            _keys.Assign(GameAction.Fire, "Z");
            _keys.Assign(GameAction.Blink, "X");
            string data = _keys.Serialize();

            var restored = new KeyConfig();
            restored.Deserialize(data);
            Assert.AreEqual("Z", restored.Get(GameAction.Fire));
            Assert.AreEqual("X", restored.Get(GameAction.Blink));
        }

        [Test]
        public void Deserialize_IgnoresGarbage()
        {
            _keys.Deserialize("nonsense,,Fire=Z,=,Blah=Q");
            Assert.AreEqual("Z", _keys.Get(GameAction.Fire));
            Assert.AreEqual("R", _keys.Get(GameAction.Sub), "壊れた項目は既定値のまま");
        }

        [Test]
        public void SaveAndLoad_UsesTheStore()
        {
            var store = new MemoryStore();
            _keys.Assign(GameAction.Lock, "G");
            _keys.Save(store);

            var loaded = new KeyConfig();
            loaded.Load(store);
            Assert.AreEqual("G", loaded.Get(GameAction.Lock));
        }

        [Test]
        public void Load_WithoutSavedData_KeepsDefaults()
        {
            var loaded = new KeyConfig();
            loaded.Load(new MemoryStore());
            Assert.AreEqual("Space", loaded.Get(GameAction.Fire));
        }

        [Test]
        public void ResetToDefault_RestoresEverything()
        {
            _keys.Assign(GameAction.Fire, "Z");
            _keys.ResetToDefault();
            Assert.AreEqual("Space", _keys.Get(GameAction.Fire));
        }

        [Test]
        public void DisplayName_IsReadable()
        {
            Assert.AreEqual("SPACE", KeyConfig.DisplayName("Space"));
            Assert.AreEqual("SHIFT左", KeyConfig.DisplayName("LeftShift"));
            Assert.AreEqual("↑", KeyConfig.DisplayName("UpArrow"));
            Assert.AreEqual("Z", KeyConfig.DisplayName("Z"));
            Assert.AreEqual("---", KeyConfig.DisplayName(""));
        }

        [Test]
        public void Labels_AreProvidedForEveryAction()
        {
            foreach (var action in KeyConfig.AllActions)
            {
                Assert.IsNotEmpty(KeyConfig.Label(action));
            }
        }

        [Test]
        public void DefaultKeys_ParseAsInputSystemKeys()
        {
            foreach (var action in KeyConfig.AllActions)
            {
                Assert.IsTrue(InputReader.TryParseKey(KeyConfig.DefaultKey(action), out _),
                    "Input System が解釈できるキー名: " + action);
            }
        }
    }

    /// <summary>乱数供給元。</summary>
    public class RandomSourceTests
    {
        [Test]
        public void Deterministic_IsRepeatable()
        {
            var a = new DeterministicRandomSource(42);
            var b = new DeterministicRandomSource(42);
            for (int i = 0; i < 20; i++) Assert.AreEqual(a.Value01(), b.Value01());
        }

        [Test]
        public void Deterministic_StaysInRange()
        {
            var rng = new DeterministicRandomSource(9);
            for (int i = 0; i < 500; i++)
            {
                float v = rng.Value01();
                Assert.That(v, Is.InRange(0f, 1f));
            }
        }

        [Test]
        public void Deterministic_DiffersBySeed()
        {
            var a = new DeterministicRandomSource(1);
            var b = new DeterministicRandomSource(2);
            Assert.AreNotEqual(a.Value01(), b.Value01());
        }

        [Test]
        public void Sequence_CyclesThroughValues()
        {
            var rng = new SequenceRandomSource(0.1f, 0.9f);
            Assert.AreEqual(0.1f, rng.Value01());
            Assert.AreEqual(0.9f, rng.Value01());
            Assert.AreEqual(0.1f, rng.Value01());
        }

        [Test]
        public void Range_MapsToInterval()
        {
            var rng = new ConstantRandomSource(0.5f);
            Assert.AreEqual(15f, rng.Range(10f, 20f));
        }

        [Test]
        public void Signed_CoversMinusOneToOne()
        {
            Assert.AreEqual(-1f, new ConstantRandomSource(0f).Signed());
            Assert.AreEqual(1f, new ConstantRandomSource(1f).Signed());
        }

        [Test]
        public void OnUnitSphere_IsNormalized()
        {
            var rng = new DeterministicRandomSource(13);
            for (int i = 0; i < 100; i++)
            {
                Assert.That(rng.OnUnitSphere().magnitude, Is.EqualTo(1f).Within(0.001f));
            }
        }

        [Test]
        public void InCone_StaysInsideTheCone()
        {
            var rng = new DeterministicRandomSource(21);
            float cos = Mathf.Cos(30f * Mathf.Deg2Rad);
            for (int i = 0; i < 100; i++)
            {
                Vector3 dir = rng.InCone(Vector3.forward, 30f);
                Assert.That(dir.magnitude, Is.EqualTo(1f).Within(0.001f));
                Assert.GreaterOrEqual(Vector3.Dot(dir, Vector3.forward), cos - 0.001f);
            }
        }

        [Test]
        public void InCone_HandlesVerticalAxis()
        {
            var rng = new DeterministicRandomSource(5);
            Vector3 dir = rng.InCone(Vector3.up, 20f);
            Assert.That(dir.magnitude, Is.EqualTo(1f).Within(0.001f));
        }
    }

    /// <summary>機体モードとサブ武器の定義。</summary>
    public class DefinitionTests
    {
        [Test]
        public void ThreeFlightModesExist()
        {
            Assert.AreEqual(3, FlightModes.Count);
            Assert.AreEqual("LIGHT", FlightModes.Get(0).EnName);
            Assert.AreEqual("STANDARD", FlightModes.Get(1).EnName);
            Assert.AreEqual("HEAVY", FlightModes.Get(2).EnName);
        }

        [Test]
        public void ModeIndex_WrapsAround()
        {
            Assert.AreSame(FlightModes.Get(0), FlightModes.Get(3));
            Assert.AreSame(FlightModes.Get(2), FlightModes.Get(-1));
        }

        [Test]
        public void NextMode_Cycles()
        {
            Assert.AreEqual(1, FlightModes.Next(0));
            Assert.AreEqual(2, FlightModes.Next(1));
            Assert.AreEqual(0, FlightModes.Next(2));
        }

        [Test]
        public void Modes_TradeArmourAgainstFirepower()
        {
            var light = FlightModes.Get(0);
            var heavy = FlightModes.Get(2);

            Assert.Greater(light.DamageMult, heavy.DamageMult, "軽量は打たれ弱い");
            Assert.Less(light.FireInterval, heavy.FireInterval, "軽量は連射が速い");
            Assert.Greater(heavy.BulletDamage, light.BulletDamage, "重装は一撃が重い");
            Assert.Greater(light.PitchRate, heavy.PitchRate, "軽量は旋回が速い");
            Assert.Greater(heavy.Mass, light.Mass);
        }

        [Test]
        public void EveryMode_HasLabels()
        {
            for (int i = 0; i < FlightModes.Count; i++)
            {
                var m = FlightModes.Get(i);
                Assert.IsNotEmpty(m.Name);
                Assert.IsNotEmpty(m.EnName);
                Assert.IsNotEmpty(m.Description);
                Assert.IsNotEmpty(m.TraitDef);
                Assert.IsNotEmpty(m.TraitFire);
                Assert.IsNotEmpty(m.TraitPower);
                Assert.Greater(m.Force, 0f);
                Assert.Greater(m.Mass, 0f);
            }
        }

        [Test]
        public void Tuning_KeepsTheArenaConsistent()
        {
            Assert.Less(Tuning.ArenaRadius, Tuning.ArenaHardRadius, "ソフト境界は硬い境界より内側");
            Assert.Less(Tuning.IdleCruiseSpeed, Tuning.MaxSpeed);
            Assert.Less(Tuning.MaxSpeed, Tuning.MaxBoostSpeed);
            Assert.Less(Tuning.SpawnDistance, Tuning.DespawnDistance, "湧いた敵がすぐ消えない");
            Assert.Greater(Tuning.WellPullRadius, Tuning.WellDamageRadius);
        }

        [Test]
        public void Tuning_MatchesTheOriginalGameRules()
        {
            Assert.AreEqual(100f, Tuning.PlayerMaxHp);
            Assert.AreEqual(1500, Tuning.ScorePerLevel);
            Assert.AreEqual(24, Tuning.VolleyCount);
            Assert.AreEqual(18, Tuning.MaxLocks);
            Assert.AreEqual(2000, Tuning.BossFirstScore);
            Assert.AreEqual(3000, Tuning.BossScoreInterval);
            Assert.AreEqual(15, Tuning.TwinShotKills);
            Assert.AreEqual(40, Tuning.TripleShotKills);
            Assert.AreEqual(100, Tuning.WispKillsPer);
            Assert.AreEqual(120f, Tuning.ChallengeTime);
        }

        [Test]
        public void WispOffsets_CoverEveryWisp()
        {
            Assert.AreEqual(Tuning.WispMax, Tuning.WispOffsets.Length);
        }

        [Test]
        public void Enemies_AreBigEnoughToTellApartFromBullets()
        {
            // 弾(半径2前後)と敵を混同しないよう、敵の見た目は一回り大きくしている
            Assert.GreaterOrEqual(Tuning.EnemySizeMin, 12f);
            Assert.Greater(Tuning.EnemyLargeSize, Tuning.EnemySizeMin);
            Assert.LessOrEqual(Tuning.EnemyLargeSize, Tuning.EnemySizeMin + Tuning.EnemySizeRange,
                "大型判定が最大サイズを超えていない(=大型が出うる)");
        }
    }

    /// <summary>マウスによる照準(機首=カメラ=照準)。</summary>
    public class MouseLookTests
    {
        [Test]
        public void MouseMovement_TurnsTheShip()
        {
            var input = new FlightInput();
            InputReader.ApplyMouseLook(ref input, new Vector2(10f, 5f), 0.05f);
            Assert.Greater(input.Yaw, 0f, "右へ動かすと右を向く");
            Assert.Greater(input.Pitch, 0f, "上へ動かすと機首が上がる");
        }

        [Test]
        public void MouseInput_IsClampedToTheAxisRange()
        {
            var input = new FlightInput();
            InputReader.ApplyMouseLook(ref input, new Vector2(9999f, -9999f), 0.05f);
            Assert.That(input.Yaw, Is.InRange(-1f, 1f));
            Assert.That(input.Pitch, Is.InRange(-1f, 1f));
        }

        [Test]
        public void MouseInput_AddsToKeyboardTurning()
        {
            var input = new FlightInput { Yaw = 0.5f };
            InputReader.ApplyMouseLook(ref input, new Vector2(4f, 0f), 0.05f);
            Assert.Greater(input.Yaw, 0.5f, "キーボードの旋回に上乗せされる");
        }

        [Test]
        public void NoMovement_LeavesInputUntouched()
        {
            var input = new FlightInput { Yaw = 0.25f, Pitch = -0.25f };
            InputReader.ApplyMouseLook(ref input, Vector2.zero, 0.05f);
            Assert.AreEqual(0.25f, input.Yaw);
            Assert.AreEqual(-0.25f, input.Pitch);
        }

        [Test]
        public void InvertY_FlipsThePitch()
        {
            var normal = new FlightInput();
            var inverted = new FlightInput();
            InputReader.ApplyMouseLook(ref normal, new Vector2(0f, 6f), 0.05f);
            InputReader.ApplyMouseLook(ref inverted, new Vector2(0f, 6f), 0.05f, invertY: true);
            Assert.AreEqual(-normal.Pitch, inverted.Pitch);
        }

        [Test]
        public void Sensitivity_ScalesTheTurn()
        {
            var slow = new FlightInput();
            var fast = new FlightInput();
            InputReader.ApplyMouseLook(ref slow, new Vector2(5f, 0f), 0.02f);
            InputReader.ApplyMouseLook(ref fast, new Vector2(5f, 0f), 0.08f);
            Assert.Greater(fast.Yaw, slow.Yaw);
        }
    }

    /// <summary>FlightInput のヘルパー。</summary>
    public class FlightInputTests
    {
        [Test]
        public void ThrustMagnitude_IgnoresBraking()
        {
            var input = new FlightInput { Throttle = -1f };
            Assert.AreEqual(0f, input.ThrustMagnitude);
        }

        [Test]
        public void ThrustMagnitude_IsClamped()
        {
            var input = new FlightInput { Throttle = 1f, Strafe = 1f, Lift = 1f };
            Assert.AreEqual(1f, input.ThrustMagnitude);
        }

        [Test]
        public void HasDirection_DetectsAnyAxis()
        {
            Assert.IsFalse(new FlightInput().HasDirection);
            Assert.IsTrue(new FlightInput { Strafe = 1f }.HasDirection);
            Assert.IsTrue(new FlightInput { Lift = -1f }.HasDirection);
            Assert.IsTrue(new FlightInput { Throttle = 1f }.HasDirection);
        }

        [Test]
        public void LocalDirection_IsNormalized()
        {
            var input = new FlightInput { Strafe = 1f, Lift = 1f };
            Assert.That(input.LocalDirection.magnitude, Is.EqualTo(1f).Within(0.001f));
            Assert.AreEqual(Vector3.zero, new FlightInput().LocalDirection);
        }

        [Test]
        public void WithoutMovement_KeepsWeaponInputs()
        {
            var input = new FlightInput
            {
                Throttle = 1f, Strafe = 1f, Yaw = 1f, Boost = true, Blink = true, Fire = true, Lock = true,
            };
            var stripped = input.WithoutMovement();

            Assert.AreEqual(0f, stripped.Throttle);
            Assert.AreEqual(0f, stripped.Strafe);
            Assert.AreEqual(0f, stripped.Yaw);
            Assert.IsFalse(stripped.Boost);
            Assert.IsFalse(stripped.Blink);
            Assert.IsTrue(stripped.Fire, "射撃入力は残る");
            Assert.IsTrue(stripped.Lock);
        }
    }

    /// <summary>コード生成メッシュ。</summary>
    public class ProcMeshTests
    {
        [Test]
        public void Shapes_HaveGeometry()
        {
            Assert.Greater(ProcMesh.Box(Vector3.one).vertexCount, 0);
            Assert.Greater(ProcMesh.Octahedron().vertexCount, 0);
            Assert.Greater(ProcMesh.Icosahedron().vertexCount, 0);
            Assert.Greater(ProcMesh.Cone(1f, 2f, 4).vertexCount, 0);
            Assert.Greater(ProcMesh.Torus(10f, 2f).vertexCount, 0);
            Assert.Greater(ProcMesh.Sphere().vertexCount, 0);
            Assert.Greater(ProcMesh.Quad(1f, 1f).vertexCount, 0);
        }

        [Test]
        public void Meshes_AreCachedByParameters()
        {
            var a = ProcMesh.Octahedron(2f);
            var b = ProcMesh.Octahedron(2f);
            var c = ProcMesh.Octahedron(3f);
            Assert.AreSame(a, b, "同じ形状は使い回す");
            Assert.AreNotSame(a, c);
        }

        [Test]
        public void Octahedron_HasEightFaces()
        {
            Assert.AreEqual(8 * 3, ProcMesh.Octahedron().triangles.Length);
        }

        [Test]
        public void Icosahedron_HasTwentyFaces()
        {
            Assert.AreEqual(20 * 3, ProcMesh.Icosahedron().triangles.Length);
        }

        [Test]
        public void Cone_PointsForward()
        {
            var mesh = ProcMesh.Cone(1f, 5f, 4);
            Assert.That(mesh.bounds.max.z, Is.EqualTo(5f).Within(0.01f), "+Z方向へ尖る");
        }

        [Test]
        public void Sphere_IsRoughlyRound()
        {
            var mesh = ProcMesh.Sphere(4f, 1);
            foreach (var v in mesh.vertices)
            {
                Assert.That(v.magnitude, Is.EqualTo(4f).Within(0.01f));
            }
        }
    }
}
