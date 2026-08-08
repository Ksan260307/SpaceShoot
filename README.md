# MyGame

3人称視点の3Dアクションゲーム。アニメ調の見た目と、スピード感のある戦闘を目指す。

## 開発環境

| | |
|---|---|
| Unity | 6000.5.4f1 |
| レンダーパイプライン | URP 17.5.0 |
| 入力 | Input System 1.19.0（旧 Input Manager は無効） |
| ビルド対象 | Windows Standalone / WebGL |

### 開発機の制約

開発機は **Intel N100（4コア4スレッド）+ 内蔵GPU + RAM 12GB**。この制約が技術選定の前提になっている。

- HDRP は使わない。URP で軽量に保つ
- エフェクトは VFX Graph ではなく従来の Particle System を使う（コンピュートシェーダ依存を避ける）
- ライトマップの GPU ベイクは避ける
- 大量のリアルタイムライト・重いポストプロセスは載せない

## ディレクトリ構成

```
MyGame/                        Unity プロジェクト
  Assets/
    Scripts/
      Core/                    シミュレーションの中核（Unity 非依存）
        Numerics/              固定小数点の数値型と決定論的な乱数
        Simulation/            状態・入力・更新規則
        Replay/                記録と再生
        Diagnostics/           自己診断
      Runtime/                 Unity とのつなぎ込み
      Player/                  簡易版の操作スクリプト（比較用）
      Editor/                  シーン生成などのエディタ拡張
    Tests/EditMode/            テストコード
    Scenes/                    シーン
```

`Assets/Scripts/Core` には Unity への参照が一切ない（`MyGame.Core.asmdef` で参照を切ってある）。おかげでエディタを起動せずにビルド・実行・テストができる。

## コアの設計方針

**同じ入力からは必ず同じ結果になる**ことを土台にしている。これが後からリプレイ・巻き戻し・協力プレイを載せるための前提になる。

- **浮動小数点を使わない** — 座標も速度も 16.16 の固定小数点（`Fix`）で計算する。丸めの違いで結果がずれない
- **乱数は状態を持たない** — シード・更新回数・対象IDから値を導く。途中から計算し直しても一致する
- **状態は2面のバッファを交互に使う** — 更新中に他のキャラクターの新しい値が見えないので、どの順番で処理しても結果が変わらない
- **記録するのは入力だけ** — 状態そのものは保存しない。版情報・乱数の起点・入力列があれば任意の時点を作り直せる
- **表示はシミュレーションへ影響しない** — 描画の補間は見た目だけで、計算には戻らない。移動方向の基準になるカメラの向きは「入力」として記録する

## 動かし方

Unity エディタのメニューから:

| メニュー | 内容 |
|---|---|
| `MyGame > シーン > シミュレーション版を作る` | コアで動く確認用シーンを生成して開く |
| `MyGame > シーン > 操作テスト（簡易版）を作る` | CharacterController 版（比較用） |
| `MyGame > 自己診断を実行` | 決定論まわりの検査を実行して Console に出す |

### 操作

| | キーボード / マウス | ゲームパッド |
|---|---|---|
| 移動 | WASD / 矢印キー | 左スティック |
| カメラ | マウス移動 | 右スティック |
| ダッシュ | Shift | L3 |
| ジャンプ | Space | A ボタン |
| カーソル解放 | Esc | — |
| 操作記録の保存 | F9 | — |

F9 を押すと、それまでの入力列が `Application.persistentDataPath` にテキストで保存される。

## テスト

Unity の Test Runner（EditMode）で実行する。`Window > General > Test Runner` を開いて **Run All**。

コアが Unity 非依存なので、Unity を起動せずに実行することもできる。エディタがプロジェクトをロックしている間はこちらが早い:

```bash
"C:/Program Files/Unity/Hub/Editor/6000.5.4f1/Editor/Data/DotNetSdk/dotnet.exe" "C:/Program Files/Unity/Hub/Editor/6000.5.4f1/Editor/Data/DotNetSdk/sdk/8.0.318/Roslyn/bincore/csc.dll" -nologo -target:library -nostdlib+ -noconfig -r:"C:/Program Files/Unity/Hub/Editor/6000.5.4f1/Editor/Data/NetStandard/ref/2.1.0/netstandard.dll" -out:core.dll $(find MyGame/Assets/Scripts/Core -name '*.cs')
```

## 実装状況

**入っているもの**

- 固定小数点の数値型（四則演算・平方根・ベクトル）
- 状態を持たない決定論的な乱数
- 移動・旋回・ジャンプ・重力
- 軸に沿った箱との当たり判定、段差の乗り越え、移動範囲の制限
- 3種類の蓄積量 — 勢い（速度から毎回求め直す）／熱（時間で戻る）／摩耗（減らない）
- 設定値とステージ形状を含む版管理。版が違う記録は再生を拒否する
- 記録の保存・読み込みと、先頭からの再計算による任意時点への復元
- 自己診断（再現性・処理順・記録からの復元・版チェック）

**まだ無いもの**

- 傾いた面（坂）の当たり判定 — 軸に沿った箱のみ対応
- キャラクター同士の当たり判定と攻撃判定
- 近傍探索・空間分割、遠景の簡略化、更新頻度の可変化
- 権限に応じた情報の出し分け、先読み、ネットワーク同期
- 状態のスナップショット（現状は常に先頭から再計算する）

## Git

> **このリポジトリが持っているのはソースコードだけです。clone しても Unity プロジェクトとしては開けません。**

`.gitignore` はホワイトリスト方式で、いったん全てを除外したうえで次だけを戻しています。

| 対象 | |
|---|---|
| `*.cs` | C# ソース |
| `*.shader` `*.hlsl` `*.cginc` `*.compute` | シェーダ |
| `*.asmdef` `*.asmref` | アセンブリ定義（コードの分割単位） |
| `README.md` `.gitignore` `.gitattributes` | リポジトリ自身の説明と設定 |

シーン・マテリアル・`.meta`・`ProjectSettings/` は入っていません。秘匿情報や大きなバイナリは、ホワイトリストに載っていない以上そもそも混入しません。

### Unity プロジェクトとして動かす場合

1. Unity Hub で **3D URP** テンプレートから新規プロジェクトを作る
2. `Assets/Scripts` と `Assets/Tests` をそのまま移す
3. `Project Settings > Player` で Input System を有効にする（`Active Input Handling` を Input System に）
4. `Project Settings > Tags and Layers` に `Player` タグを追加する
5. メニュー `MyGame > シーン > シミュレーション版を作る` でシーンを生成する

シーンはエディタ拡張から作り直せるので、マテリアルも含めて手作業での復元は不要です。

### コードだけを動かす場合

`Assets/Scripts/Core` は Unity に依存していないので、Unity を入れずにビルドもテストもできます（「テスト」を参照）。こちらは clone 直後にそのまま動きます。
