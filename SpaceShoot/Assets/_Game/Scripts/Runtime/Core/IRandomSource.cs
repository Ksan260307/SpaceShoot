using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// 乱数の供給元。テストでは決定的な実装に差し替えられるよう抽象化している。
    /// </summary>
    public interface IRandomSource
    {
        /// <summary>[0,1) の一様乱数。</summary>
        float Value01();
    }

    /// <summary>UnityEngine.Random を使う本番用の実装。</summary>
    public sealed class UnityRandomSource : IRandomSource
    {
        public static readonly UnityRandomSource Shared = new UnityRandomSource();
        public float Value01() => Random.value;
    }

    /// <summary>線形合同法による決定的な乱数(テスト・リプレイ用)。</summary>
    public sealed class DeterministicRandomSource : IRandomSource
    {
        private uint _state;

        public DeterministicRandomSource(uint seed = 1u)
        {
            _state = seed == 0u ? 1u : seed;
        }

        public float Value01()
        {
            // Numerical Recipes の LCG。上位ビットのみを使って偏りを抑える。
            _state = unchecked(_state * 1664525u + 1013904223u);
            return (_state >> 8) / 16777216f;
        }
    }

    /// <summary>常に同じ値を返す乱数(境界値テスト用)。</summary>
    public sealed class ConstantRandomSource : IRandomSource
    {
        private readonly float _value;
        public ConstantRandomSource(float value) { _value = value; }
        public float Value01() => _value;
    }

    /// <summary>与えた列を順に返す乱数(分岐を狙い撃ちするテスト用)。</summary>
    public sealed class SequenceRandomSource : IRandomSource
    {
        private readonly float[] _values;
        private int _index;

        public SequenceRandomSource(params float[] values)
        {
            _values = values != null && values.Length > 0 ? values : new[] { 0f };
        }

        public float Value01()
        {
            float v = _values[_index % _values.Length];
            _index++;
            return v;
        }
    }

    /// <summary>乱数の便利メソッド。</summary>
    public static class RandomExtensions
    {
        /// <summary>[min,max) の一様乱数。</summary>
        public static float Range(this IRandomSource rng, float min, float max)
            => min + rng.Value01() * (max - min);

        /// <summary>[-1,1) の一様乱数。</summary>
        public static float Signed(this IRandomSource rng) => rng.Value01() * 2f - 1f;

        /// <summary>単位球面上の一様な方向。</summary>
        public static Vector3 OnUnitSphere(this IRandomSource rng)
        {
            float z = rng.Signed();
            float t = rng.Value01() * Mathf.PI * 2f;
            float r = Mathf.Sqrt(Mathf.Max(0f, 1f - z * z));
            return new Vector3(r * Mathf.Cos(t), r * Mathf.Sin(t), z);
        }

        /// <summary>axis を中心とした半角 coneDeg の円錐内の方向。</summary>
        public static Vector3 InCone(this IRandomSource rng, Vector3 axis, float coneDeg)
        {
            axis = axis.sqrMagnitude > 1e-6f ? axis.normalized : Vector3.forward;
            float cosMax = Mathf.Cos(coneDeg * Mathf.Deg2Rad);
            float z = Mathf.Lerp(cosMax, 1f, rng.Value01());
            float t = rng.Value01() * Mathf.PI * 2f;
            float r = Mathf.Sqrt(Mathf.Max(0f, 1f - z * z));
            Vector3 tangent = Vector3.Cross(axis, Mathf.Abs(axis.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
            Vector3 bitangent = Vector3.Cross(axis, tangent);
            return (tangent * (r * Mathf.Cos(t)) + bitangent * (r * Mathf.Sin(t)) + axis * z).normalized;
        }
    }
}
