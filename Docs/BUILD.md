# ビルド手順

すべてコマンドラインで完結します。Unity Editorの画面操作は要りません。

## 必要なもの

- Windows 10 / 11(64ビット)
- Unity **6000.6.9f1**(Windows Build Support / Mono)
- Direct3D 12対応GPU。描画テストと撮影は実GPUで動かします
- Windows PowerShell 5.1以上、Git

パッケージの版は `Packages/packages-lock.json` で固定しています(HDRP / Core RP 17.6.0 ほか)。

## 手順

```powershell
powershell -ExecutionPolicy Bypass -File Scripts\doctor.ps1
```

環境を調べ、`Reports/environment.json` に書きます。

```powershell
powershell -ExecutionPolicy Bypass -File Scripts\setup.ps1
```

HDRPアセット、Player設定、アセット一覧、シーンを作ります。何度実行しても同じ結果になります。

```powershell
powershell -ExecutionPolicy Bypass -File Scripts\generate.ps1
```

派生データをすべて作り直し、`Validation.ValidateProject` で検査します。

```powershell
powershell -ExecutionPolicy Bypass -File Scripts\build.ps1 -Configuration Release
```

`Builds/Release/MissileCircus.exe` ができます。

```powershell
powershell -ExecutionPolicy Bypass -File Scripts\test.ps1
```

EditMode、PlayMode、Player内の自己テストを順に実行します。実行数が0のときは失敗として扱います。

## そのほかのスクリプト

| スクリプト | 内容 |
|---|---|
| `run.ps1` | Playerを起動。`--demo-*` 引数をそのまま渡せます |
| `screenshot.ps1` | 時刻、視点、画風、画質を指定して撮影。`-Plan Scripts\capture-ui.json` で一括撮影 |
| `film.ps1` | 全編をMP4に書き出し。`-Width`、`-Height`、`-Fps`、`-Style` を指定できます |
| `docs-images.ps1` | 撮影した画像から、文書用の画像を組み立て |
| `bench-web.mjs` | 比較用に、元のWeb版を同じPCで計測(Node.js) |
| `benchmark.ps1` | ウォームアップ後、同じ条件で繰り返し計測。画面より大きい解像度は `-Offscreen` を付け、画面に出さずに描いて計測 |
| `package.ps1` | ZIPとSHA256を作り、展開した複製を起動して描画まで確認 |
| `dev.sh` | 開発用。常駐させたバッチEditorへ再読込、撮影、ビルドを依頼します(Git Bash) |

共通の引数は `-ProjectPath`、`-UnityPath`、`-ReportDir`、`-TimeoutSec` です。Unityは既定の場所とUnity Hubの設定から探します。制限時間を超えたときに止めるのは、スクリプト自身が起動したプロセスだけです。

## Playerの引数

| 引数 | 値 |
|---|---|
| `--demo-chapter` | Prelude / Swarm / Breakthrough / Counterpoint / Ascension / Infinity / Epilogue |
| `--demo-time` | 0–180(秒) |
| `--demo-camera` | director / free / follow / orbit / trail / overview / photo |
| `--demo-pose` | `x,y,z,yaw,pitch[,fov]`(メートルと度。pitchは上向きが正) |
| `--demo-style` | cinematic / cel |
| `--demo-quality` | Low / Medium / High / Ultra |
| `--demo-hide` | 描かない層をカンマで区切って指定。clouds / smoke / glow / forms / crafts / ao / blur / post。層ごとの負荷を調べるときに使用 |
| `--demo-ui` | film / explore / studio / hidden |
| `--demo-language` | ja / en |
| `--demo-paused`、`--demo-mute`、`--demo-auto-exit` | なし |
| `--demo-capture`、`--demo-size`、`--demo-warm-frames` | 保存先、`幅x高さ`(計測でも使えます。画面に出さずにその大きさで描きます)、描画を落ち着かせるフレーム数 |
| `--demo-capture-plan` | 撮影計画のJSON |
| `--demo-benchmark`、`--demo-duration`、`--demo-warmup`、`--demo-runs` | 保存先、秒、秒、回数 |
| `--demo-sequence`、`--demo-fps` | 全コマの保存先フォルダ、1秒あたりのコマ数。`--demo-time` と `--demo-duration` で範囲を指定 |
| `--demo-settle` | 書き出しでカットの直後に描き直す回数。初期値12。0にすると、通常再生と同じ最初の1コマをそのまま保存 |
| `--demo-soak` | 連続動作の確認。`--demo-duration` で長さを指定。`--demo-soak-every` で操作の間隔(秒)、`--demo-soak-only` で操作の種類(`style`、`quality`、`seek` など)を絞れます |
| `--demo-self-test` | 自己テスト |

終了コードは、0が正常、2が引数の誤り、3が許可していない保存先、4が処理の失敗、5が自己テストの不合格、6が例外です。書き込み先は、実行フォルダ、アプリのフォルダ、アプリの設定フォルダ、写真フォルダに限っています。

## うまくいかないとき

- **「The project is open in an editor」**: 同じプロジェクトを開いているUnityを閉じてから、もう一度実行します。
- **初回だけ長い**: パッケージの取得とシェーダーの変換があります。2回目からは短くなります。
- **ログの場所**: `Reports/*.log` に、スクリプトごとに残ります(Gitの管理外です)。
