using UnityEngine;

namespace GravityZero
{
    /// <summary>
    /// ウィスプ(支援ビット)。100機撃破ごとに1機増え、機体の定位置へ遅れて追従しながら
    /// 1秒ごとに近くの敵へ単発弾を撃つ。
    /// </summary>
    public sealed class WispActor : MonoBehaviour
    {
        public int Index;
        public bool Equipped;

        /// <summary>機体からの定位置(ローカル)へ、少し遅れて追従する。</summary>
        public void Follow(float dt, Vector3 playerPosition, Quaternion playerRotation, float time)
        {
            Vector3 offset = Tuning.WispOffsets[Mathf.Clamp(Index, 0, Tuning.WispOffsets.Length - 1)];
            float bob = Mathf.Sin(time * 4f + Index * 2.1f) * 4f;
            Vector3 target = playerPosition + playerRotation * (offset + Vector3.up * bob);

            float follow = Mathf.Clamp01(dt * 8f);
            transform.position = Vector3.Lerp(transform.position, target, follow);
            transform.Rotate(new Vector3(115f, 170f, 0f) * dt, Space.Self);
        }

        public void SetEquipped(bool equipped)
        {
            Equipped = equipped;
            if (gameObject.activeSelf != equipped) gameObject.SetActive(equipped);
        }
    }
}
