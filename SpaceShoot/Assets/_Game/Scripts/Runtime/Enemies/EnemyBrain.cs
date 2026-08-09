using UnityEngine;

namespace GravityZero
{
    /// <summary>敵の行動フェーズ。</summary>
    public enum EnemyPhase
    {
        /// <summary>進入:出現位置から持ち場へ詰める。</summary>
        Approach,
        /// <summary>滞空:自機の前方で並走しながら撃ち合う。</summary>
        Engage,
        /// <summary>離脱:横か後方へ抜けて去る。</summary>
        Break,
    }

    /// <summary>自機の状態(敵から見た狙い先)。</summary>
    public struct PlayerAnchor
    {
        public Vector3 Position;
        public Vector3 Velocity;
        /// <summary>
        /// 敵が合わせる速度。自機の「基本速度」を渡すので、
        /// ブーストで加速したぶんだけ敵を置き去りにできる。
        /// </summary>
        public Vector3 Pace;

        public PlayerAnchor(Vector3 position, Vector3 velocity)
        {
            Position = position;
            Velocity = velocity;
            Pace = velocity;
        }

        public PlayerAnchor(Vector3 position, Vector3 velocity, Vector3 pace)
        {
            Position = position;
            Velocity = velocity;
            Pace = pace;
        }

        public static PlayerAnchor At(Vector3 position) => new PlayerAnchor(position, Vector3.zero);
    }

    /// <summary>敵1機ぶんの運動状態。MonoBehaviour から切り離してテストできるようにしている。</summary>
    [System.Serializable]
    public struct EnemyState
    {
        public Vector3 Position;
        public Vector3 Velocity;
        public EnemyKind Kind;
        /// <summary>蛇行の位相。</summary>
        public float WavePhase;
        /// <summary>次弾までの時間。</summary>
        public float FireTimer;
        /// <summary>重力球に吸われているか(隊形維持の上書きを止める)。</summary>
        public bool WellPulled;
        /// <summary>基準の突入速度。</summary>
        public float CruiseSpeed;

        // ---------- 行動フェーズ ----------
        public EnemyPhase Phase;
        /// <summary>いまのフェーズの残り時間(進入では経過時間の上限に使う)。</summary>
        public float PhaseTimer;
        /// <summary>編隊の進行方向(出現時に固定)。</summary>
        public Vector3 StationForward;
        /// <summary>編隊内での横位置(進行方向成分を除いた出現位置)。</summary>
        public Vector3 StationLateral;
        /// <summary>自機の前方どれだけの距離に張り付くか。</summary>
        public float EngageDistance;
        /// <summary>離脱する向き(出現位置から決める)。</summary>
        public Vector3 BreakDirection;
        /// <summary>自機に追い越されてからの経過時間。猶予を過ぎると消える。</summary>
        public float BehindTimer;
        /// <summary>攻撃(滞空)をやり遂げてから離脱に入ったか。</summary>
        public bool CompletedEngage;
    }

    /// <summary>敵がこのフレームに行う射撃。</summary>
    public struct EnemyFireOrder
    {
        /// <summary>撃つか。</summary>
        public bool Wants;
        /// <summary>同時に撃つ弾数。</summary>
        public int Count;
        /// <summary>散弾の広がり(度)。</summary>
        public float SpreadDeg;

        public static readonly EnemyFireOrder None = new EnemyFireOrder();
    }

    /// <summary>
    /// 敵の思考。
    ///
    /// 「自機へ突っ込んで通り過ぎる」だけだと画面内にいる時間が短く戦いにならないため、
    /// 進入 → 滞空 → 離脱 の3フェーズで動かす。
    ///
    ///   進入 … 出現位置から、自機の前方にある持ち場へ詰める
    ///   滞空 … 自機の前進ぶんを足して並走し、隊形を保ったまま撃ち合う
    ///   離脱 … 時間切れ・至近距離で、突撃型は自機へ突っ込み、他は横へ抜ける
    ///
    /// 持ち場は「編隊の横位置(出現時に固定)＋自機の進んだぶん＋滞空距離」で決まる。
    /// 自機の左右位置には追従しないので、編隊の隊形と「避ける・撃ち崩す」判断が残る。
    /// </summary>
    public static class EnemyBrain
    {
        /// <summary>砲撃型が撃てる最大距離。</summary>
        public const float GunnerFireRange = 1100f;

        /// <summary>種類ごとの滞空距離。</summary>
        public static float EngageDistance(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.Gunner: return Tuning.EngageDistanceGunner;
                case EnemyKind.Weave: return Tuning.EngageDistanceWeave;
                default: return Tuning.EngageDistanceRush;
            }
        }

        /// <summary>
        /// 突撃型が突撃に移るまでの滞空時間。
        /// 蛇行型・砲撃型は時間では離脱せず、倒されるまで自機の前方に居座る。
        /// </summary>
        public static float EngageDuration(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.Gunner: return Tuning.EngageDurationGunner;
                case EnemyKind.Weave: return Tuning.EngageDurationWeave;
                default: return Tuning.EngageDurationRush;
            }
        }

        /// <summary>種類ごとの発射間隔。</summary>
        public static float FireInterval(EnemyKind kind)
        {
            switch (kind)
            {
                case EnemyKind.Gunner: return Tuning.GunnerFireInterval;
                case EnemyKind.Weave: return Tuning.WeaveFireInterval;
                default: return Tuning.RushFireInterval;
            }
        }

        /// <summary>種類ごとの射撃内容(弾数と広がり)。</summary>
        public static EnemyFireOrder FireOrderFor(EnemyKind kind)
        {
            switch (kind)
            {
                // 砲撃型:3発の散弾。まとめて避けさせる
                case EnemyKind.Gunner:
                    return new EnemyFireOrder { Wants = true, Count = 3, SpreadDeg = Tuning.EnemySpreadDeg };
                // 蛇行型:2発の散弾
                case EnemyKind.Weave:
                    return new EnemyFireOrder { Wants = true, Count = 2, SpreadDeg = Tuning.EnemySpreadDeg };
                // 突撃型:狙った1発
                default:
                    return new EnemyFireOrder { Wants = true, Count = 1, SpreadDeg = 0f };
            }
        }

        /// <summary>持ち場(自機の前方にある、編隊内での定位置)。</summary>
        public static Vector3 StationPoint(in EnemyState state, Vector3 playerPosition)
        {
            Vector3 forward = state.StationForward.sqrMagnitude > 1e-4f
                ? state.StationForward.normalized
                : Vector3.forward;
            float playerAlong = Vector3.Dot(playerPosition, forward);
            return state.StationLateral + forward * (playerAlong + state.EngageDistance);
        }

        /// <summary>自機の位置だけを与える簡易版(テスト・単機用)。</summary>
        public static void Step(ref EnemyState state, Vector3 playerPosition, int level, float dt,
            out EnemyFireOrder order)
            => Step(ref state, PlayerAnchor.At(playerPosition), level, dt, out order);

        /// <summary>1フレーム進める。</summary>
        public static void Step(ref EnemyState state, PlayerAnchor player, int level, float dt,
            out EnemyFireOrder order)
        {
            order = EnemyFireOrder.None;

            Vector3 delta = player.Position - state.Position;
            float dist = delta.magnitude;
            Vector3 dir = dist > 1e-4f ? delta / dist : Vector3.forward;

            float steer = DifficultyCurve.EnemySteer(level);
            float accel = (Tuning.EnemyAccelBase + steer * 2f) * dt;
            float cruise = state.CruiseSpeed > 1f ? state.CruiseSpeed : Tuning.EnemySpeedMin;

            // 自機に追い越されたか。追い越されている間は持ち場へ戻ろうとせず、
            // そのまま流れる(ゴムひものように追いすがらない)。
            // 自機が減速して再び前に出れば、猶予内なら撃ち合いを再開できる。
            bool behind = IsBehind(state, player.Position);
            state.BehindTimer = behind ? state.BehindTimer + dt : 0f;

            // 至近距離に入ったら軌道を確定させる(直前の吸い付きをなくす)。
            // ここまで来た敵は「攻撃を仕掛けた」とみなす
            if (state.Phase != EnemyPhase.Break && dist < Tuning.EnemyCommitDistance)
            {
                EnterBreak(ref state, dir, completed: true);
            }

            switch (state.Phase)
            {
                case EnemyPhase.Approach:
                    if (!behind) StepApproach(ref state, player, cruise, accel, dt, level);
                    break;
                case EnemyPhase.Engage:
                    if (!behind) StepEngage(ref state, player, dir, cruise, accel, dt);
                    break;
                default:
                    StepBreak(ref state, dir, dist, accel, dt);
                    break;
            }

            // 振り切られた敵がいつまでも追いかけてこないよう、速度に上限を設ける
            state.Velocity = Vector3.ClampMagnitude(state.Velocity, Tuning.EnemyMaxSpeed);

            // ---------- 射撃(離脱中は撃たない) ----------
            state.FireTimer -= dt;
            if (state.FireTimer <= 0f)
            {
                if (state.Phase != EnemyPhase.Break && CanFire(state, dir, dist))
                {
                    state.FireTimer = FireInterval(state.Kind);
                    order = FireOrderFor(state.Kind);
                }
                else
                {
                    // 条件が合わなければ少し待って撃ち直す
                    state.FireTimer = Tuning.EnemyFireRetry;
                }
            }

            state.WellPulled = false; // 吸引フラグは1フレームで消費する
            state.Position += state.Velocity * dt;
        }

        /// <summary>進入:持ち場へ詰める。届いたら滞空へ移る。</summary>
        private static void StepApproach(ref EnemyState state, PlayerAnchor player,
            float cruise, float accel, float dt, int level)
        {
            Vector3 station = StationPoint(state, player.Position);
            Vector3 toStation = station - state.Position;

            Vector3 desired = toStation.sqrMagnitude > 1f
                ? toStation.normalized * (cruise * Tuning.EnemyApproachSpeedMult) + player.Pace
                : player.Pace;
            desired = ClampToPace(desired, player.Pace, cruise);
            state.Velocity = Vector3.MoveTowards(state.Velocity, desired, accel);

            state.PhaseTimer -= dt;
            bool arrived = toStation.magnitude < state.EngageDistance * 0.35f + 60f;
            if (arrived || state.PhaseTimer <= 0f)
            {
                state.Phase = EnemyPhase.Engage;
                state.PhaseTimer = EngageDuration(state.Kind);
            }
        }

        /// <summary>
        /// 滞空:自機の前進ぶんを足して並走しながら、持ち場へ寄せる。
        /// これで画面内に留まり、撃ち合いが成立する。
        /// </summary>
        private static void StepEngage(ref EnemyState state, PlayerAnchor player, Vector3 dir,
            float cruise, float accel, float dt)
        {
            Vector3 station = StationPoint(state, player.Position);

            // 蛇行型は持ち場のまわりで横に振れる
            if (state.Kind == EnemyKind.Weave && !state.WellPulled)
            {
                state.WavePhase += dt * Tuning.WeaveRate;
                Vector3 side = Vector3.Cross(state.StationForward, Vector3.up);
                if (side.sqrMagnitude < 1e-4f) side = Vector3.right;
                station += side.normalized * (Mathf.Sin(state.WavePhase) * Tuning.WeaveAmplitude);
            }

            // 自機と同じ速度で進みつつ、ずれたぶんだけ持ち場へ引き戻す
            // 自機の「基本速度」に合わせて進む。ブーストされたぶんは付いていけない
            Vector3 correction = (station - state.Position) * Tuning.EnemyStationGain;
            Vector3 desired = player.Pace + Vector3.ClampMagnitude(correction, cruise * 1.6f);
            desired = ClampToPace(desired, player.Pace, cruise);
            state.Velocity = Vector3.MoveTowards(state.Velocity, desired, accel);

            // 突撃型だけは一定時間で突撃に移る。ほかは倒されるまで前方に居座る
            // (勝手に流れて消えると戦いにならないため)
            if (state.Kind == EnemyKind.Rush)
            {
                state.PhaseTimer -= dt;
                if (state.PhaseTimer <= 0f) EnterBreak(ref state, dir, completed: true);
            }
        }

        /// <summary>離脱:突撃型は自機へ突っ込み、他は横へ抜ける。</summary>
        private static void StepBreak(ref EnemyState state, Vector3 dir, float dist, float accel, float dt)
        {
            // 至近距離では進路を変えない(プレイヤーが軌道を読めるように)
            if (dist < Tuning.EnemyCommitDistance) return;

            Vector3 desired = state.BreakDirection * Tuning.EnemyBreakSpeed;
            state.Velocity = Vector3.MoveTowards(state.Velocity, desired, accel);
        }

        /// <summary>
        /// 進行方向の速さを自機の基本速度までに抑える。
        /// これがないと、持ち場へ戻ろうとする補正でブースト中の自機にも食らいついてしまい、
        /// 「ダッシュしても抜けられない」ことになる。横方向の補正はそのまま残す。
        /// </summary>
        private static Vector3 ClampToPace(Vector3 desired, Vector3 pace, float cruise)
        {
            float paceSpeed = pace.magnitude;
            if (paceSpeed < 1e-3f) return desired;

            Vector3 dir = pace / paceSpeed;
            float along = Vector3.Dot(desired, dir);
            float maxAlong = paceSpeed + cruise * 0.15f; // ほんの少しだけ詰め寄れる
            if (along > maxAlong) desired -= dir * (along - maxAlong);
            return desired;
        }

        /// <summary>離脱へ移る。向きは種類ごとに決める。</summary>
        /// <param name="completed">攻撃をやり遂げた上での離脱か(取り逃がし判定に使う)</param>
        private static void EnterBreak(ref EnemyState state, Vector3 dirToPlayer, bool completed)
        {
            state.Phase = EnemyPhase.Break;
            state.PhaseTimer = 0f;
            if (completed) state.CompletedEngage = true;

            if (state.Kind == EnemyKind.Rush)
            {
                // 突撃型はそのまま自機へ突っ込む
                state.BreakDirection = dirToPlayer;
                return;
            }

            // それ以外は横へ逃げつつ後方へ抜ける
            Vector3 forward = state.StationForward.sqrMagnitude > 1e-4f
                ? state.StationForward.normalized
                : Vector3.forward;
            Vector3 lateral = state.StationLateral;
            lateral -= forward * Vector3.Dot(lateral, forward);
            if (lateral.sqrMagnitude < 1f) lateral = Vector3.Cross(forward, Vector3.up);
            if (lateral.sqrMagnitude < 1e-4f) lateral = Vector3.right;

            state.BreakDirection = (lateral.normalized * 0.7f - forward * 0.7f).normalized;
        }

        /// <summary>
        /// いま撃てるか。近すぎる/遠すぎるときは撃たない。
        /// (背後から不意に撃たれる理不尽を避けるため)
        /// </summary>
        private static bool CanFire(in EnemyState state, Vector3 dirToPlayer, float distance)
        {
            if (distance < Tuning.EnemyFireMinDistance) return false;
            if (distance > GunnerFireRange) return false;

            // 滞空中は自機と並走する(速度は自機と同じ向き)ため、速度で判定すると撃てなくなる。
            // 「自機より前方にいるか」で見て、追い越されたら撃たないようにする
            // (背後から撃たれると奥行型では避けようがないため)
            Vector3 forward = state.StationForward.sqrMagnitude > 1e-4f
                ? state.StationForward.normalized
                : Vector3.forward;
            return Vector3.Dot(dirToPlayer, forward) < 0.1f;
        }

        /// <summary>自機に追い越されているか(編隊の進行方向で見る)。</summary>
        public static bool IsBehind(in EnemyState state, Vector3 playerPosition)
        {
            Vector3 forward = state.StationForward.sqrMagnitude > 1e-4f
                ? state.StationForward.normalized
                : Vector3.forward;
            return Vector3.Dot(state.Position - playerPosition, forward) < 0f;
        }

        /// <summary>
        /// 敵が消滅すべきか。
        /// 追い越された直後に即消滅させると「敵が勝手に消えた」ように見えるので、
        /// 少しの猶予を置く(その間に自機が減速すれば撃ち合いを再開できる)。
        /// </summary>
        public static bool ShouldDespawn(in EnemyState state, Vector3 playerPosition,
            FlightStyle style = FlightStyle.Field)
        {
            if ((state.Position - playerPosition).sqrMagnitude >
                Tuning.DespawnDistance * Tuning.DespawnDistance) return true;

            if (style == FlightStyle.Depth)
            {
                // 追い越されて猶予を過ぎたら片付ける(アリーナの制限は無い)
                return state.BehindTimer > Tuning.EnemyBehindGrace;
            }
            return state.Position.sqrMagnitude > Tuning.ArenaHardRadius * Tuning.ArenaHardRadius * 1.44f;
        }
    }
}
