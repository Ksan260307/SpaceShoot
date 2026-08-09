# GRAVITY ZERO

奥から迫る敵を撃ち落とす宇宙戦闘機シューター。
おまけとして、3D空間を自由に飛び回れるフリーフライトモードを積んでいる。

Three.js製の `gravity-zero-app` を Unity 6 / URP へ移植したもの。

## 2つの飛び方

| | 使うモード | 内容 |
|---|---|---|
| **奥行型** | 通常プレイ / チャレンジ | 機首は常に前を向き、上下左右へ動いて奥から来る敵を撃つ。前進は自動 |
| **フィールド型** | フリーフライト | 3D空間を自由に飛び回れる。**曲技飛行(宙返り・Uターン・バレルロール)はこちらだけ** |

ゼロシフト(瞬間移動)も飛び方で変わる — 奥行型では**左右への回避**、フィールド型では**前方への長距離ワープ**。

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
| 空間 | XY平面の移動 + Z自動スクロールの擬似3D | 同じ奥行型 + **フィールド型のフリーフライト**を追加 |
| 照準 | 常に画面奥 | **マウスで照準**(フィールド型では機首=カメラも兼ねる) |
| 機動 | 平行移動のみ | フィールド型ではピッチ/ヨー/ロール + **宙返り・Uターン・バレルロール** |
| 接触 | 敵に当たるとダメージ | **接触ダメージ無し**。被弾は敵弾だけ |
| 雑魚敵 | 突っ込んでくるだけ(砲撃型のみ射撃) | **10種類の編隊**で出現し、**全タイプが撃ち返す** |
| ロックオン表示 | 無し | 捕捉した敵に**細い青い円**のマーカー |
| 索敵 | 不要 | **3Dレーダー**・画面外ボス方向表示(フィールド型で効く) |
| 画面 | キー操作 | タイトル・リザルト・ヘルプは**ボタンで操作**(キーも使える) |

スコア / レベル / コンボ / グレイズ / サブ武器4種 / ボス / ウィスプ / ショット進化 /
チャレンジ・フリーフライト / ランキング / キーコンフィグ は元作のルールをそのまま引き継いでいる。

## 操作

共通:

| 操作 | 入力 |
|---|---|
| 照準 | マウス移動 |
| ショット / 一斉ロックオン | マウス左 / 右(`SPACE` / `F` でも可) |
| サブ武器 / ブースト / ゼロシフト / モード切替 | `R` / `E` / `Q` / `左SHIFT` |

ブーストは**ゲージ制**（満タンから約2.5秒、離せば1秒後から回復。押しっぱなしでは回復しない）。
雑魚敵は自機の**基本速度に追従**して前方に居座るので、**ブーストしたときだけ**編隊を抜き去れる。
抜き去った敵はスコアを捨てることになる。
| ヘルプ(一時停止) | `H` |

奥行型(通常プレイ / チャレンジ):

| 操作 | 入力 |
|---|---|
| 上下移動 | `W` `S` / `↑` `↓` / マウス上下 |
| 左右移動 | `A` `D` / `←` `→` / マウス左右 |
| 前進 | 自動(`E` のブーストで加速) |
| ゼロシフト | `Q` + 左右入力(左右へ瞬間移動) |

フィールド型(フリーフライト):

| 操作 | 入力 |
|---|---|
| スロットル(前進 / ブレーキ) | `W` / `S` |
| 旋回(横滑りを伴う) | `A` / `D` |
| 機首の上げ下げ / ロール | `↑` `↓` / `←` `→` |
| 平行移動(スライド) | `左ALT` + 方向 |
| **宙返り** | `W` を2回 |
| **Uターン**(進行方向を反転) | `S` を2回 |
| **バレルロール**(実行中は敵弾を弾く) | `A` / `D` を2回 |
| ゼロシフト | `Q`(機首方向へ長距離ワープ) |

タイトル・リザルト・ヘルプはボタンをクリックして操作する。
ゲームパッド(左スティック=旋回、右スティック=スライド、トリガー=スロットル)にも対応。

## 敵

雑魚敵は**10種類の編隊(ウェーブ)**から抽選して送り込まれる。

| 編隊 | 内容 | 出現レベル |
|---|---|---|
| SINGLE | 単機 | 1 |
| LINE | 横一列(5機) | 1 |
| COLUMN | 縦一列(4機・時間差) | 1 |
| VEE | V字(5機) | 1 |
| DIAGONAL | 斜めの流れ(6機・時間差) | 1 |
| WALL | 壁(6機・中央が空いている) | 2 |
| PINCER | 左右からの挟み撃ち(4機) | 2 |
| GUN NEST | 砲台陣(砲撃型3機) | 2 |
| RING | 円陣(6機) | 3 |
| ACE | 隊長機+護衛(5機) | 4 |

敵は「進入 → 滞空 → 離脱」で動く。滞空中は自機の基本速度に合わせて前方に居座り続けるので、
倒すかブーストで抜き去るまで撃ち合いになる（突撃型だけは数秒で突撃に移る）。
同時に画面へ出る数はレベルとともに増える（10機 → 最大30機）。

3タイプとも撃ち返してくる。

| タイプ | 動き | 射撃 |
|---|---|---|
| 突撃型 | まっすぐ突っ込む | 狙った単発 |
| 蛇行型 | 横へ大きく蛇行 | 2発の散弾 |
| 砲撃型 | 距離を保って回り込む | 3発の散弾 |

理不尽にならないよう、至近距離・遠距離・自機を追い越したあとは撃たず、
画面上の敵弾数にも上限を設けている。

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
      Flight/     飛行モデル(奥行型/フィールド型)、曲技飛行  ← Unity非依存の純ロジック
      Combat/     主砲・ロックオン・サブ武器・重力球・耐久     ← 同上
      Enemies/    敵とボスの思考、編隊パターン、出現制御       ← 同上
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
| FlexUnit / Space Game Icon Set | HUDアイコン |
| Blender製の機体メッシュ(`Assets/_Game/Art`) | 雑魚機・ボス機。サブメッシュ4枚に装甲/差し色/発光ラインを割り当てる |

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
