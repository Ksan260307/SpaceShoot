using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// 軸入力のダブルタップを検出する。スターフォックス風の曲技(宙返り・バレルロール)を
    /// 「移動キーの2回押し」で出すために使う。
    ///
    /// 1回目の入力 → いったん中立へ戻る → 猶予時間内に同じ向きへ再入力、で成立。
    /// </summary>
    public sealed class DoubleTapDetector
    {
        private readonly float _window;
        private readonly float _threshold;

        /// <summary>直前フレームで倒れていた向き(-1/0/+1)。</summary>
        private int _lastDir;
        /// <summary>1回目のタップの向き。0なら待機中。</summary>
        private int _pendingDir;
        /// <summary>1回目のタップからの経過時間。</summary>
        private float _pendingAge;
        /// <summary>1回目のタップの後、いったん中立に戻ったか。</summary>
        private bool _released;

        public DoubleTapDetector(float window = 0f, float threshold = 0.5f)
        {
            _window = window > 0f ? window : Tuning.DoubleTapWindow;
            _threshold = threshold;
        }

        /// <summary>待機中の1回目タップの向き(テスト・デバッグ用)。</summary>
        public int PendingDirection => _pendingDir;

        public void Reset()
        {
            _lastDir = 0;
            _pendingDir = 0;
            _pendingAge = 0f;
            _released = false;
        }

        /// <summary>
        /// 軸の値を与え、ダブルタップが成立した向き(-1 / 0 / +1)を返す。
        /// </summary>
        public int Feed(float axis, float dt)
        {
            int dir = 0;
            if (axis >= _threshold) dir = 1;
            else if (axis <= -_threshold) dir = -1;

            if (_pendingDir != 0)
            {
                _pendingAge += dt;
                if (_pendingAge > _window)
                {
                    // 猶予切れ。いま倒れているならそれを新しい1回目として扱う
                    _pendingDir = 0;
                    _released = false;
                }
            }

            int result = 0;
            bool pressedNow = dir != 0 && _lastDir != dir;

            if (pressedNow)
            {
                if (_pendingDir == dir && _released && _pendingAge <= _window)
                {
                    result = dir;
                    _pendingDir = 0;
                    _released = false;
                }
                else
                {
                    _pendingDir = dir;
                    _pendingAge = 0f;
                    _released = false;
                }
            }
            else if (dir == 0 && _pendingDir != 0)
            {
                _released = true;
            }

            _lastDir = dir;
            return result;
        }
    }
}
