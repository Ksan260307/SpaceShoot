using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// GameDirector のうち、毎フレーム回る戦闘まわり(飛翔体の更新と当たり判定)。
    ///
    /// ここは 1フレームに数千回まわるため、他とは違う書き方を意図的にしている。
    ///   ・ラムダを渡す ForEachActive ではなく添字ループ(呼ぶたびの closure 生成を避ける)
    ///   ・位置は Transform ではなく各アクタが持つ写し(Position)を読む
    ///     (Transform への読み書きはネイティブ呼び出しで、総当たりでは無視できない)
    ///   ・弾が1つも飛んでいないプールは丸ごと飛ばす
    /// </summary>
    public sealed partial class GameDirector
    {
        // ==================================================================
        // 飛翔体
        // ==================================================================

        private void UpdateProjectilePools(float dt)
        {
            StepProjectiles(_bullets, dt);
            StepProjectiles(_lasers, dt);
            StepProjectiles(_comets, dt);
            StepProjectiles(_missiles, dt);
        }

        private void StepProjectiles(ActorPool<Projectile> pool, float dt)
        {
            if (pool.ActiveCount == 0) return;

            var items = pool.Items;
            Vector3 origin = Flight.Position;
            float despawn2 = Tuning.DespawnDistance * Tuning.DespawnDistance;

            for (int i = 0; i < items.Count; i++)
            {
                var p = items[i];
                if (!p.IsActive) continue;

                if (p.Retarget && (p.Target == null || !p.Target.IsAlive))
                {
                    CollectTargets();
                    p.Target = HomingSolver.FindNearest(p.Position, _targetBuffer);
                }

                if (!p.Step(dt) || (p.Position - origin).sqrMagnitude > despawn2)
                {
                    pool.Release(p);
                }
            }
        }

        // ==================================================================
        // 敵
        // ==================================================================

        private void UpdateEnemies(float dt, bool playing)
        {
            var enemies = _enemies.Items;
            if (_enemies.ActiveCount == 0) return;

            // 敵が合わせるのは「自機の基本速度」。ブーストしたぶんだけ置き去りにできる
            Vector3 pace = Flight.Style == FlightStyle.Depth
                ? Vector3.forward * Tuning.DepthCruiseSpeed
                : Flight.Forward * Mathf.Min(Flight.ForwardSpeed, Tuning.EnemyMaxSpeed * 0.8f);
            var anchor = new PlayerAnchor(Flight.Position, Flight.Velocity, pace);

            for (int i = 0; i < enemies.Count; i++)
            {
                var enemy = enemies[i];
                if (!enemy.IsActive) continue;

                if (playing)
                {
                    Vector3 pull = Well.PullDelta(enemy.Position, dt);
                    if (pull != Vector3.zero) enemy.ApplyPull(pull);
                }

                if (!enemy.Step(dt, anchor, Score.Level, out var fire, Flight.Style))
                {
                    DespawnEnemy(enemy);
                    continue;
                }

                if (fire.Wants && playing) FireEnemyShot(enemy, fire);

                // 重力球の継続ダメージ
                if (playing && Well.IsInDamageRadius(enemy.Position, enemy.Size))
                {
                    if (DamageEnemy(enemy, Tuning.WellDps * dt)) continue;
                }

                if (HitByPool(_bullets, enemy, enemy.HitRadius, 0.6f)) continue;
                if (HitByPool(_lasers, enemy, enemy.ProjectileRadius, 0.8f)) continue;
                if (HitByPool(_comets, enemy, enemy.ProjectileRadius, 0.8f)) continue;
                if (HitByPool(_missiles, enemy, enemy.ProjectileRadius, 0.8f)) continue;

                // 照射ビーム
                if (Sub.BeamActive && IsInBeam(enemy.Position, enemy.Size))
                {
                    enemy.ReactToHit();
                    if (DamageEnemy(enemy, Tuning.BeamDps * dt)) continue;
                }

                // 接触ダメージは廃止。敵とはすり抜け、被弾は弾によるものだけにしている
                // グレイズ(敵すれすれ通過)
                if (playing && !enemy.Grazed)
                {
                    float reach = enemy.Size + Tuning.PlayerHitRadius + Tuning.GrazePad;
                    if ((enemy.Position - Flight.Position).sqrMagnitude < reach * reach)
                    {
                        enemy.Grazed = true;
                        Score.RegisterGraze();
                        if (Audio != null) Audio.Play(Sfx.LockOn, 0.25f);
                    }
                }
            }
        }

        /// <summary>
        /// プールの弾を敵に当てる。敵を倒したら true(その敵はもう居ないので呼び出し側は次へ進む)。
        /// </summary>
        private bool HitByPool(ActorPool<Projectile> pool, EnemyActor enemy, float radius, float vfxScale)
        {
            if (pool.ActiveCount == 0) return false;

            var items = pool.Items;
            Vector3 center = enemy.Position;
            float r2 = radius * radius;

            for (int i = 0; i < items.Count; i++)
            {
                var p = items[i];
                if (!p.IsActive) continue;
                if ((p.Position - center).sqrMagnitude >= r2) continue;

                if (Vfx != null) Vfx.Play(VfxDirector.Hit, p.Position, vfxScale);
                pool.Release(p);
                enemy.ReactToHit();
                if (DamageEnemy(enemy, p.Damage)) return true;
            }
            return false;
        }

        private bool IsInBeam(Vector3 position, float radius)
        {
            Vector3 local = Quaternion.Inverse(Flight.Rotation) * (position - Flight.Position);
            if (local.z < 0f || local.z > Tuning.BeamRange) return false;
            float r = Tuning.BeamRadius + radius;
            return local.x * local.x + local.y * local.y < r * r;
        }

        /// <summary>敵にダメージを与える。倒したら true。</summary>
        public bool DamageEnemy(EnemyActor enemy, float amount)
        {
            if (enemy == null || !enemy.IsActive) return false;
            enemy.Hp -= amount;
            if (enemy.Hp > 0f) return false;
            DestroyEnemy(enemy, true);
            return true;
        }

        private void DestroyEnemy(EnemyActor enemy, bool awardScore)
        {
            Vector3 pos = enemy.Position;
            LockOn.Remove(enemy);
            _enemies.Release(enemy);
            _targetsDirty = true;

            if (Vfx != null) Vfx.Play(VfxDirector.Explosion, pos, 1f, enemy.TintColor);
            if (Audio != null) Audio.Play(Sfx.Explosion, 0.5f);

            if (!awardScore) return;

            int gained = Score.RegisterKill(enemy.IsLarge);
            // 何点入ったかをその場に出す(手応えと、コンボが伸びている実感のため)
            if (Ui != null && Ui.Popups != null)
            {
                Ui.Popups.Show(pos, "+" + gained,
                    Score.Combo >= 3 ? UiFactory.Gold : new Color(0.85f, 0.95f, 1f));
            }
            if (ItemDrops.ShouldDrop(Rng, Sub.HasWeapon)) SpawnPickup(pos, ItemDrops.PickType(Rng));
        }

        private void DespawnEnemy(EnemyActor enemy)
        {
            LockOn.Remove(enemy);
            _enemies.Release(enemy);
            _targetsDirty = true;
        }

        /// <summary>
        /// 敵の射撃。弾数と広がりは種類ごとに変わる。
        /// 画面上の敵弾が増えすぎたときは見送り、避けられない弾幕にならないようにする。
        /// </summary>
        private void FireEnemyShot(EnemyActor enemy, EnemyFireOrder order)
        {
            int count = Mathf.Max(1, order.Count);
            if (_enemyShots.ActiveCount + count > Tuning.MaxEnemyShots) return;

            Vector3 origin = enemy.Position;
            Vector3 dir = Flight.Position - origin;
            if (dir.sqrMagnitude < 1e-4f) return;
            dir.Normalize();

            Vector3 side = Vector3.Cross(dir, Vector3.up);
            side = side.sqrMagnitude > 1e-4f ? side.normalized : Vector3.right;

            for (int i = 0; i < count; i++)
            {
                var shot = _enemyShots.Get();
                if (shot == null) break;

                // -1..+1 に割り振って左右へ広げる
                float t = count == 1 ? 0f : (i / (float)(count - 1)) * 2f - 1f;
                Vector3 aim = Quaternion.AngleAxis(t * order.SpreadDeg, Vector3.Cross(side, dir)) * dir;

                shot.CruiseSpeed = 0f;
                shot.Launch(origin, aim * Tuning.GunnerShotSpeed, Tuning.EnemyShotDamage, 5f);
            }
            if (Audio != null) Audio.Play(Sfx.Shot, 0.25f);
        }

        // ==================================================================
        // ボス
        // ==================================================================

        private void UpdateBoss(float dt, bool playing)
        {
            if (_boss == null) return;

            if (_boss.Dying)
            {
                if (_boss.StepDying(dt))
                {
                    Vector3 pos = _boss.transform.position;
                    if (Vfx != null) Vfx.Play(VfxDirector.BigExplosion, pos, 2.2f);
                    if (Audio != null) Audio.Play(Sfx.Explosion);
                    if (CameraRig != null) CameraRig.AddShake(1.6f);
                    _boss.Deactivate();
                }
                else if (Random.value < dt * 16f && Vfx != null)
                {
                    Vfx.Play(VfxDirector.Explosion,
                        _boss.transform.position + Random.insideUnitSphere * 60f, 0.9f);
                }
                return;
            }

            if (!_boss.Active) return;

            var action = _boss.Step(dt, Flight.Position, Score.Level, Flight.Style);
            if (playing && action.FireAimed)
            {
                foreach (var v in BossBrain.AimedShotVelocities(_boss.transform.position, Flight.Position))
                {
                    var shot = _enemyShots.Get();
                    if (shot == null) break;
                    shot.CruiseSpeed = 0f;
                    shot.Launch(_boss.transform.position, v, Tuning.BossShotDamage, 6f);
                }
            }
            if (playing && action.FireRadial)
            {
                float baseAngle = Rng.Value01() * Mathf.PI * 2f;
                foreach (var v in BossBrain.RadialShotVelocities(_boss.transform.position, Flight.Position, baseAngle))
                {
                    var shot = _enemyShots.Get();
                    if (shot == null) break;
                    shot.CruiseSpeed = 0f;
                    shot.Launch(_boss.transform.position, v, Tuning.BossShotDamage, 6f);
                }
                if (Audio != null) Audio.Play(Sfx.Volley, 0.5f);
            }

            // 弾との衝突
            BossHitByPool(_bullets, _boss.HitRadius, 0.7f);
            BossHitByPool(_lasers, _boss.HitRadius + 6f, 0.9f);
            BossHitByPool(_comets, _boss.HitRadius + 6f, 0.9f);
            BossHitByPool(_missiles, _boss.HitRadius + 6f, 0.9f);

            if (playing && Sub.BeamActive && _boss.Active && IsInBeam(_boss.transform.position, _boss.Size))
            {
                HitBoss(Tuning.BeamDps * dt);
            }

            // 接触ダメージは廃止(ボスも同じ。被弾は弾によるものだけ)
        }

        private void BossHitByPool(ActorPool<Projectile> pool, float radius, float vfxScale)
        {
            if (pool.ActiveCount == 0 || _boss == null || !_boss.Active) return;

            var items = pool.Items;
            Vector3 center = _boss.transform.position;
            float r2 = radius * radius;

            for (int i = 0; i < items.Count; i++)
            {
                var p = items[i];
                if (!p.IsActive) continue;
                if ((p.Position - center).sqrMagnitude >= r2) continue;

                if (Vfx != null) Vfx.Play(VfxDirector.Hit, p.Position, vfxScale);
                pool.Release(p);
                HitBoss(p.Damage);
                if (!_boss.Active) return;
            }
        }

        /// <summary>ボスにダメージを与える。</summary>
        public void HitBoss(float amount)
        {
            if (_boss == null || !_boss.Active) return;
            if (!_boss.TakeDamage(amount)) return;

            _boss.Active = false;
            _boss.Dying = true;
            _targetsDirty = true;
            _boss.DyingTime = 0f;
            LockOn.Remove(_boss);

            // 残っているボス弾を消す(理不尽な被弾を防ぐ)
            var shots = _enemyShots.Items;
            for (int i = 0; i < shots.Count; i++)
            {
                var s = shots[i];
                if (!s.IsActive) continue;
                if (Vfx != null) Vfx.Play(VfxDirector.Hit, s.Position, 0.4f);
                _enemyShots.Release(s);
            }

            Score.RegisterBossDefeat();
            BossDirector.OnDefeated(Score.Score);
            SpawnPickup(_boss.transform.position, ItemType.Repair);
            if (Vfx != null) Vfx.Play(VfxDirector.Explosion, _boss.transform.position, 1.6f);
            if (CameraRig != null) CameraRig.AddShake(0.6f);
        }

        // ==================================================================
        // 敵弾・アイテム・隕石
        // ==================================================================

        private void UpdateEnemyShots(float dt, bool playing)
        {
            if (_enemyShots.ActiveCount == 0) return;

            var items = _enemyShots.Items;
            Vector3 player = Flight.Position;
            float hit = Tuning.PlayerHitRadius + 8f;
            float hit2 = hit * hit;

            for (int i = 0; i < items.Count; i++)
            {
                var s = items[i];
                if (!s.IsActive) continue;

                if (!s.Step(dt))
                {
                    _enemyShots.Release(s);
                    continue;
                }

                // 重力球は敵弾も飲み込む
                if (Well.EatsShotAt(s.Position))
                {
                    if (Vfx != null) Vfx.Play(VfxDirector.Hit, s.Position, 0.4f);
                    _enemyShots.Release(s);
                    continue;
                }

                if (!playing) continue;
                if ((s.Position - player).sqrMagnitude >= hit2) continue;

                if (Aerobatics.IsDeflecting)
                {
                    // バレルロール中は弾き飛ばす
                    if (Vfx != null) Vfx.Play(VfxDirector.Hit, s.Position, 0.8f);
                    _enemyShots.Release(s);
                    continue;
                }

                _enemyShots.Release(s);
                DamagePlayer(s.Damage);
            }
        }

        private void UpdatePickups(float dt, bool playing)
        {
            if (_pickups.ActiveCount == 0) return;

            var items = _pickups.Items;
            for (int i = 0; i < items.Count; i++)
            {
                var item = items[i];
                if (!item.IsActive) continue;

                bool taken = item.Step(dt, Flight.Position, out bool expired);
                if (expired)
                {
                    _pickups.Release(item);
                    continue;
                }
                if (!taken || !playing) continue;

                if (item.Type == ItemType.Repair)
                {
                    Vitals.Heal(Tuning.RepairHeal);
                    Score.AddScore(Tuning.RepairScore);
                }
                else
                {
                    Sub.Equip(SubWeapons.FromItem(item.Type));
                    Score.AddScore(Tuning.ItemScore);
                }
                if (Audio != null) Audio.Play(Sfx.Pickup);
                _pickups.Release(item);
            }
        }

        /// <summary>アイテムを落とす。</summary>
        public PickupActor SpawnPickup(Vector3 position, ItemType type)
        {
            var item = _pickups.Get();
            if (item == null) return null;
            Vector3 vel = Rng.OnUnitSphere() * 30f;
            item.Setup(type, position, vel, _pickupMaterials[(int)type]);
            return item;
        }

        private void UpdateMeteors(float dt)
        {
            float despawn2 = Tuning.DespawnDistance * Tuning.DespawnDistance;

            for (int i = 0; i < _meteors.Count; i++)
            {
                var m = _meteors[i];
                m.Step(dt);

                // 遠すぎる(奥行型では後ろへ抜けた)隕石は湧き直させ、景観を保つ
                bool passed = Flight.Style == FlightStyle.Depth &&
                              m.Position.z < Flight.Position.z - 250f;
                if (passed || (m.Position - Flight.Position).sqrMagnitude > despawn2)
                {
                    m.Respawn(Flight.Position, Rng, Flight.Style);
                    continue;
                }

                if (MeteorHitByPool(_bullets, m, m.HitRadius, 0f)) continue;
                if (MeteorHitByPool(_comets, m, m.ProjectileRadius, 0.7f)) continue;
                if (MeteorHitByPool(_missiles, m, m.ProjectileRadius, 0.7f)) continue;

                if (Sub.BeamActive && IsInBeam(m.Position, m.Size))
                {
                    if (DamageMeteor(m, Tuning.BeamDps * dt)) continue;
                }
                if (Well.IsInDamageRadius(m.Position, m.Size))
                {
                    DamageMeteor(m, Tuning.WellDps * dt);
                }
            }
        }

        /// <summary>隕石に弾を当てる。壊れたら true。</summary>
        private bool MeteorHitByPool(ActorPool<Projectile> pool, MeteorActor meteor, float radius, float vfxScale)
        {
            if (pool.ActiveCount == 0) return false;

            var items = pool.Items;
            Vector3 center = meteor.Position;
            float r2 = radius * radius;

            for (int i = 0; i < items.Count; i++)
            {
                var p = items[i];
                if (!p.IsActive) continue;
                if ((p.Position - center).sqrMagnitude >= r2) continue;

                if (vfxScale > 0f && Vfx != null) Vfx.Play(VfxDirector.Hit, p.Position, vfxScale);
                pool.Release(p);
                if (DamageMeteor(meteor, p.Damage)) return true;
            }
            return false;
        }

        /// <summary>隕石にダメージを与える。壊れたら true。</summary>
        public bool DamageMeteor(MeteorActor meteor, float amount)
        {
            if (meteor == null || !meteor.TakeDamage(amount)) return false;

            if (Vfx != null) Vfx.Play(VfxDirector.Explosion, meteor.Position, 1.1f,
                new Color(0.6f, 0.67f, 0.73f));
            if (Audio != null) Audio.Play(Sfx.Explosion, 0.4f);
            if (Rng.Value01() < Tuning.RockDropChance) SpawnPickup(meteor.Position, ItemDrops.PickType(Rng));
            meteor.Respawn(Flight.Position, Rng, Flight.Style);
            return true;
        }
    }
}
