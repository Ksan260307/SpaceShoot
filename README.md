# GRAVITY ZERO

3Dフィールドを自由に飛び回る、宇宙戦闘機シューター。

Three.js製の `gravity-zero-app` を Unity 6 / URP へ移植し、
**フィールド型の3D自由飛行**と**スターフォックス風の曲技飛行**を足したもの。

## 開発環境

| | |
|---|---|
| Unity | 6000.5.4f1 |
| レンダーパイプライン | URP 17.5.0 |
| 入力 | Input System 1.19.0(旧 Input Manager は無効) |
| ビルド対象 | Windows Standalone |

内蔵GPU前提のため、影・不透明コピー・深度テクスチャは切り、
Bloom も段数を落としてある(`SpaceShoot/Rebuild Game Scene` が自動で設定する)。

## 移植で変わったところ

| | 元(gravity-zero-app) | 本作 |
|---|---|---|
| 空間 | XY平面の移動 + Z自動スクロールの擬似3D | 半径2200のアリーナを**全方向へ自由飛行** |
| 前進 | 常に自動で前進 | **W/Sのスロットル操作**。無入力でも巡航速度で少しずつ前進する |
| 機動 | 平行移動のみ | ピッチ / ヨー / ロール + **宙返り・Uターン・バレルロール** |
| 照準 | 常に画面奥 | **マウスで機首=カメラ=照準**を操作 |
| 敵の出現 | 画面奥から一列 | 自機を包む球殻上(7割は正面の円錐内) |
| 接触 | 敵に当たるとダメージ | **接触ダメージ無し**。被弾は敵弾だけ |
| ゼロシフト | 短距離の横移動 | **前方へ520の長距離ワープ** |
| 索敵 | 不要(前しか無い) | **3Dレーダー**・ロックオンマーカー・画面外ボス方向表示 |

スコア / レベル / コンボ / グレイズ / サブ武器4種 / ボス / ウィスプ / ショット進化 /
チャレンジ・フリーフライト / ランキング / キーコンフィグ は元作のルールをそのまま引き継いでいる。

## 操作

| 操作 | 入力 |
|---|---|
| 照準(機首=カメラ) | マウス移動 |
| ショット / 一斉ロックオン | マウス左 / 右(`SPACE` / `F` でも可) |
| スロットル(前進 / ブレーキ) | `W` / `S` |
| 旋回(横滑りを伴う) | `A` / `D` |
| 機首の上げ下げ / ロール | `↑` `↓` / `←` `→` |
| 平行移動(スライド) | `左ALT` + 方向 |
| **宙返り** | `W` を2回 |
| **Uターン**(進行方向を反転) | `S` を2回 |
| **バレルロール**(実行中は敵弾を弾く) | `A` / `D` を2回 |
| サブ武器 / ブースト / ゼロシフト / モード切替 | `R` / `E` / `Q` / `左SHIFT` |
| ヘルプ(一時停止) | `H` |
| タイトル:通常 / チャレンジ / フリー / 開始レベル | `1` / `2` / `3` / `L` |
| リザルト:リスタート / タイトル | `R` / `T` |

ゲームパッド(左スティック=旋回、右スティック=スライド、トリガー=スロットル)にも対応。

## ゲームの流れ

- 敵を倒すとスコアが入り、1500点ごとにレベルが上がって出現数・速度・耐久が増える(各項目に上限あり)
- 2.5秒以内の連続撃破でコンボ倍率が最大2倍まで伸びる
- 15機でツイン、40機でトリプルショット。100機ごとにウィスプ(最大3機)が追従して自動で撃つ
- 2000点で大型機が出現。撃破ごとに3000点間隔で再来する
- 撃破した敵はサブ武器(ハルバード / コメット / ホーミングミサイル / グラビティウェル)や修理アイテムを落とす
- 敵すれすれを通過するとグレイズボーナス

## ディレクトリ構成

```
SpaceShoot/                          Unity プロジェクト
  Assets/_Game/
    Scripts/Runtime/
      Core/       調整値・機体モード・乱数/保存の抽象化
      Flight/     飛行モデル、曲技飛行、ダブルタップ検出      ← Unity非依存の純ロジック
      Combat/     主砲・ロックオン・サブ武器・重力球・耐久     ← 同上
      Enemies/    敵とボスの思考、出現制御                    ← 同上
      Progress/   スコア・難易度・ランキング・キー設定         ← 同上
      Entities/   敵/ボス/弾/アイテム/隕石/ウィスプの実体
      View/       メッシュ・マテリアル・カメラ・VFXの生成
      UI/         HUD・レーダー・ロックマーカー・各画面
      Audio/      効果音の合成とBGM
      Game/       GameDirector(進行役)/ GameBootstrap(起動)
    Scripts/Editor/   シーン・アセット参照・VFXの自動生成、バッチ実行
    Tests/EditMode/   純ロジックの単体テスト
    Tests/PlayMode/   組み上がったゲームの統合テスト
```

ゲームロジックの中核(Flight / Combat / Enemies / Progress)は MonoBehaviour に依存しない
素のC#クラスで書いてあり、EditModeテストからそのまま検証できる。

**シーンに置いてあるのは `GameBootstrap` 1個だけ**で、カメラ・ライト・自機・敵・UI・プールは
すべて実行時にコードが組み立てる。

## 使っているアセット

| アセット | 用途 |
|---|---|
| SpaceSkies Free | スカイボックス(Purple 2K) |
| Deep_In_Space | BGM |
| Magic Pig Games / Unique Projectiles Volume 2 | コメット・ミサイル・重力球・爆発・発射炎 |
| FlexUnit / Space Game Icon Set | HUDアイコン(ロックマーカー等) |

- Unique Projectiles Volume 2 のプレハブは別売パッケージ側のマテリアルを参照していて、
  そのままではマゼンタになる。`VfxPrefabBuilder` が URP の加算マテリアルを割り当てた複製を
  `Assets/_Game/Prefabs/Vfx/` へ自動生成し、そちらを使っている
- 通常ショット・レーザー・敵弾は数が多く、購入VFX(1個あたり4〜10個のパーティクルシステム)を
  付けると内蔵GPUで重いため、軽い軌跡表示にしている。
  `GameDirector.HeavyProjectileVfx = true` で購入VFXに戻せる
- 効果音はコードで合成している(元作の Web Audio の音作りを移植)

## テスト

EditMode(純ロジック)と PlayMode(統合)の2本立て。

```bash
"C:\Program Files\Unity\Hub\Editor\6000.5.4f1\Editor\Unity.exe" -batchmode -nographics -projectPath SpaceShoot -runTests -testPlatform EditMode -testResults editmode.xml
```

```bash
"C:\Program Files\Unity\Hub\Editor\6000.5.4f1\Editor\Unity.exe" -batchmode -nographics -projectPath SpaceShoot -runTests -testPlatform PlayMode -testResults playmode.xml
```

## ビルドと動作確認

```bash
# シーン・アセット参照・VFX・asmdef をまとめて再生成(clone 直後はこれ)
"C:\Program Files\Unity\Hub\Editor\6000.5.4f1\Editor\Unity.exe" -batchmode -nographics -quit -projectPath SpaceShoot -executeMethod GravityZero.EditorTools.BatchTools.SetupAll
```

```bash
# Windows向けビルド
"C:\Program Files\Unity\Hub\Editor\6000.5.4f1\Editor\Unity.exe" -batchmode -nographics -projectPath SpaceShoot -executeMethod GravityZero.EditorTools.BatchTools.BuildWindowsPlayer -gzoutput Build/GravityZero.exe
```

```bash
# 自動デモを走らせてスクリーンショットを撮る(人が触らずに動作確認できる)
Build/GravityZero.exe -gzcapture shots -screen-width 1600 -screen-height 900 -screen-fullscreen 0
```

エディタからは メニュー **SpaceShoot** に
`Rebuild Game Scene` / `Rebuild Game Assets` / `Restore Assembly Definitions` / `Open Game Scene`。

## Git

> **このリポジトリが持っているのは自作のソースコードだけです。clone しても Unity プロジェクトとしてはそのまま開けません。**

`.gitignore` はホワイトリスト方式で、いったん全てを除外したうえで
`README.md` `.gitignore` と `Assets/_Game/**/*.cs` だけを戻している。
購入アセット・`Library/`・`.meta`・シーン・マテリアル・`ProjectSettings/` は入っていない。

シーン・マテリアル・アセット参照・`.asmdef` はすべてエディタ拡張から再生成できるので、
Unity プロジェクトに `Assets/_Game/Scripts` と `Assets/_Game/Tests` を置いて
`BatchTools.SetupAll` を一度走らせれば復元できる(購入アセットは各自でインポートすること)。
