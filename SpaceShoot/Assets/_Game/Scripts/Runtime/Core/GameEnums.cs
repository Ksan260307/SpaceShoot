namespace GravityZero
{
    /// <summary>プレイの種類。</summary>
    public enum GameMode
    {
        /// <summary>通常。被弾あり、ランキング対象。</summary>
        Normal,
        /// <summary>無敵+制限時間のスコアアタック。</summary>
        Challenge,
        /// <summary>敵が湧かない練習モード。</summary>
        Free,
    }

    /// <summary>飛び方の型。モードによって使い分ける。</summary>
    public enum FlightStyle
    {
        /// <summary>
        /// 奥行型。機首は常に前を向き、上下左右へ動いて奥から来る敵を撃つ。
        /// 通常プレイとチャレンジモードはこちら。
        /// </summary>
        Depth,

        /// <summary>
        /// フィールド型。3D空間を自由に飛び回れる。曲技飛行が使えるのはこちらだけ。
        /// フリーフライトモードで使う。
        /// </summary>
        Field,
    }

    /// <summary>画面遷移の状態。</summary>
    public enum GameState
    {
        Title,
        Playing,
        Paused,
        GameOver,
    }

    /// <summary>敵の行動タイプ。</summary>
    public enum EnemyKind
    {
        /// <summary>突撃型:まっすぐ突っ込む。</summary>
        Rush,
        /// <summary>蛇行型:大きく揺れながら接近する。</summary>
        Weave,
        /// <summary>砲撃型:距離を保って撃ってくる(レベル2以降)。</summary>
        Gunner,
    }

    /// <summary>サブ武器の種類。</summary>
    public enum SubWeaponType
    {
        None,
        /// <summary>押している間だけ照射する貫通レーザー。</summary>
        Halberd,
        /// <summary>単発の誘導弾。</summary>
        Comet,
        /// <summary>10発を撒いてから追尾するミサイル。</summary>
        Missile,
        /// <summary>停留して敵を吸い込む重力球。</summary>
        Gravity,
    }

    /// <summary>ドロップアイテムの種類。</summary>
    public enum ItemType
    {
        Repair,
        Halberd,
        Comet,
        Missile,
        Gravity,
    }

    /// <summary>曲技飛行(スターフォックス風)の種類。</summary>
    public enum ManeuverType
    {
        None,
        /// <summary>宙返り:前方へ一回転して同じ向きへ戻る。</summary>
        Loop,
        /// <summary>Uターン:縦に half loop して進行方向を反転する。</summary>
        UTurn,
        /// <summary>バレルロール:横回転しながら弾を弾く。</summary>
        BarrelRollLeft,
        /// <summary>バレルロール(右)。</summary>
        BarrelRollRight,
    }

    /// <summary>キーコンフィグの対象になる操作。</summary>
    public enum GameAction
    {
        Fire,
        Sub,
        Lock,
        Boost,
        Blink,
        ModeSwitch,
        Help,
    }
}
