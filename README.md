日本語 | [English](README.en.md)

# MISSILE CIRCUS — BEYOND THE SKY

![雲海の上を飛ぶ白い機体と、後ろに広がる無数の軌跡](Docs/Images/01_main.jpg)
*77秒、「煙の回廊」の終わり。Windows版の実行画面*

180秒の空のメガデモと、その空を自由に歩ける探索アプリです。Unity 6とHDRPで作りました。

機体、雲、煙、海、音楽、画面の部品まで、すべてをプログラムで計算しています。外部の3Dモデル、画像、音源は1つも使っていません。

- **映像として見る** — 7章、39カット、音楽つきの3分間
- **止めて歩く** — どの瞬間でも時間を止め、雲の中や機体のそばへ移動できます
- **2つの画風** — 写実的な「シネマ」と、輪郭線のある「セル画」を、再生中に切り替えられます

**[Windows版をダウンロード](https://github.com/kumi0708/unity-missile-circus/releases/latest)** — 展開して `MissileCircus.exe` を開くだけです。同じページに、全編を書き出した動画(MP4、1080p60)もあります。

> 登場する機体と飛翔体は、映像のための創作です。軌跡は曲線の数式で描いており、実在の兵器の誘導や性能を再現するものではありません。

## 7つの章

![7つの章の代表的な画面](Docs/Images/03_chapters.jpg)

| 秒 | 章 | 内容 |
|---|---|---|
| 0–20 | 雲海の静寂 | 夜明けの雲海を、一機が渡る |
| 20–50 | 交錯 | 数百の軌跡が空に形をつくる |
| 50–80 | 煙の回廊 | 火と煙の回廊を抜けて |
| 80–110 | 舞う軌跡 | 交差し、編まれ、ほどける曲線 |
| 110–150 | 上昇 | 青から紺へ、空の果てまで |
| 150–175 | 光の造形 | 軌跡は光の彫刻になる |
| 175–180 | 静けさ | ひとつの光 |

カットごとのねらいは[絵コンテ](Docs/STORYBOARD.md)にあります。

![雲の谷を行く機体と空中母艦](Docs/Images/02_wide.jpg)
*16秒、「雲海の静寂」。遠くの3機は全長220 mの空中母艦*

## 2つの画風

![上がシネマ、下がセル画。時刻と視点は同じ](Docs/Images/20_styles.jpg)
*66秒、77秒、101秒。上がシネマ、下がセル画。時刻、視点、軌跡の数は同じです*

## 3つの画面

| 画面 | できること |
|---|---|
| **FILM** | 映像を見る。再生、停止、0.03–2倍速、逆再生、コマ送り、ループ |
| **EXPLORE** | 空を歩く。自由、追従、周回、光跡、俯瞰の視点と、ブックマーク |
| **STUDIO** | 中身を見る。層の表示、機体の断面やワイヤーフレーム、画質、フレーム時間 |

![EXPLORE画面](Docs/Images/71_ui_explore.jpg)
*EXPLORE。対象と視点を選びます*

![STUDIO画面](Docs/Images/72_ui_studio.jpg)
*STUDIO。描画の層を外したり、作りを調べたりできます*

![写真モード](Docs/Images/74_ui_photo.jpg)
*写真モード。画角、傾き、露出を変えて、最大8K(7680×4320)で保存します*

画面の左上には、実測のFPSと、Unityの版、グラフィックスAPI、画質、解像度が常に表示されます。クリックすると、ビルド情報、実行環境、アプリの構成が開きます。

![構成パネル](Docs/Images/73_ui_about.jpg)
*「この作品について」の構成タブ*

## 時間を操る

![停止と移動を繰り返しても同じ絵に戻る](Docs/Images/41_time_control.jpg)
*左: 再生して止めた画面。中: 別の時刻へ移動してから戻した画面。右: 差を8倍に強めたもの*

作品のすべての状態は「時刻の関数」です。粒子の過去を記録していないので、どの時刻へ飛んでも、逆に再生しても、同じ瞬間には同じ空が現れます。

## 操作

| キー | 動作 |
|---|---|
| Space | 再生 / 停止 |
| ← → | 1フレーム移動(Shiftで1秒) |
| [ ] | 前の章 / 次の章 |
| - = | 速度を下げる / 上げる |
| Backspace | 逆再生の切り替え |
| 1 – 6 | 監督 / 自由 / 追従 / 周回 / 光跡 / 俯瞰 |
| W A S D、Q E | 移動、下降 / 上昇(Shiftで速く、Ctrlでゆっくり) |
| マウスのドラッグ、ホイール | 見回す、前後・距離 |
| R | 映像の視点に戻る |
| B | 視点を保存 |
| C | シネマ / セル画 |
| P | 写真モード |
| H | 操作部を隠す |
| F1 | ヘルプ |

ゲームパッドでも操作できます。画面の文字は日本語と英語を切り替えられます。

## 必要な環境

- Windows 10 / 11(64ビット)
- Direct3D 12または11に対応したGPU。VRAM 6 GB以上を推奨
- 動作を確認した環境: GeForce RTX 2060 6 GB、Core i7-9750H、メモリ16 GB、Windows 11
- ネットワーク接続は不要です

バージョン1.0.0。配布ZIPのSHA256は `4d2d3a6ff3257ed19caaf4bbf9f21f6e7c1d3fc68ed6aeff11069720c7e6178e` です。署名のない実行ファイルのため、Windowsが確認画面を出すことがあります。

**ご注意** 点滅する光や速いカメラの動きがあります。設定の「低刺激モード」で弱められます。

## 性能

![章ごとのフレーム時間](Docs/Images/80_performance.svg)

<!-- n:perfshort_ja -->

| 画質 | 解像度 | 画風 | API | 平均fps | p95 ms | 1% low fps | GPU ms | ほかの処理 |
|---|---|---|---|---:|---:|---:|---:|---:|
| 高 | 1920×1080 | シネマ | D3D12 | 111.2 | 12.76 | 52.9 | 7.53 | 4.0 |

GeForce RTX 2060、Core i7-9750H、Windows 11。180秒の全編を等速で再生し、複数回測った行は中央値です。「ほかの処理」は、計測中に別のプログラムが使っていたCPUのコア数の最大です。この値が大きい行は、本来より遅く出ています。

未計測(N/A): 画質「中」、画質「低」、画質「最高」、2560×1440、3840×2160、セル画、Direct3D 11。
<!-- /n -->

計測の方法と全条件は[技術解説の第15章](Docs/TECHNIQUES.md#15-性能)にあります。

## 技術のあらまし

くわしい説明と画像は[技術解説](Docs/TECHNIQUES.md)にあります。

| 領域 | 方法 |
|---|---|
| 時間 | 倍精度の時計と、時刻から全状態を求める設計 |
| 軌跡 | 数式とスプライン。乱数の種は `708` |
| 機体 | 超楕円の断面をつなぐロフトと、NACA翼型 |
| 空 | 散乱の表(Hillaireの方式)、レイマーチした雲、演出で置いた雲の塔 |
| 煙 | Compute Shaderで毎フレーム作り直す粒子、基数ソート、6方向の陰影、間接描画 |
| 合成 | HDRPのCustom Passで、雲、煙、空気を奥行きの順に重ねる |
| 音 | Burstで合成する72小節の音楽と、空間音響 |
| 画面 | UI ToolkitをC#だけで構築 |

![機体ができるまで](Docs/Images/30_craft_build.jpg)
*機体の作り。断面、ワイヤーフレーム、法線、UV、部位、パネル、LOD、完成*

![合成の各層](Docs/Images/50_smoke_layers.jpg)
*描画の層。機体、雲、煙、光*

![雲を4つの方向から](Docs/Images/61_clouds.jpg)
*雲は背景の絵ではなく、上からも下からも見られる立体です*

## 元のWeb版との違い

この作品は、作者が公開しているWebGL作品 [itano-circus](https://github.com/kumi0708/itano-circus) を出発点に、Unity向けに一から作り直したものです。コードや素材は移していません。

<!-- n:web_ja -->

| 1920×1080、44秒間 | Web版(実写調) | Unity版(シネマ、画質「高」) |
|---|---:|---:|
| 平均fps(コマの間隔) | 319.1 | 95.9 |
| 平均fps(描画の完了まで待つ方式) | 148.3 | N/A |
| 1% low fps | 39.7 | 51.1 |
| p95 ms | 7.00 | 14.17 |
| GPU ms | 2.76 | 9.53 |
| 描いた煙の粒(最大) | 52,630 | 75,690 |
| 長さ | 44秒 | 180秒 |
| 雲と煙の重なり | 煙が常に手前 | 奥行きの順。互いに影を落とす |
| 音 | なし | 音楽と効果音 |

<!-- /n -->
速さではWeb版が上です。Unity版は、雲と煙を細かく描き、互いの影まで計算するため、1コマにかかるGPUの時間が長くなっています。

条件と数え方の違いは[比較の記録](Docs/COMPARISON_WEB.md)にあります。Unreal Engine 5では計測していないため、その欄はN/Aです。

## 自分でビルドする

Unity 6000.6.9f1とGitがあれば、コマンドだけで作れます。Editorの画面操作は要りません。

```powershell
powershell -ExecutionPolicy Bypass -File Scripts\doctor.ps1
```

```powershell
powershell -ExecutionPolicy Bypass -File Scripts\setup.ps1
```

```powershell
powershell -ExecutionPolicy Bypass -File Scripts\build.ps1 -Configuration Release
```

```powershell
powershell -ExecutionPolicy Bypass -File Scripts\test.ps1
```

`Assets/MissileCircus/Generated` と `Settings` の中身は、`Scripts\generate.ps1` で作り直せます。引数の一覧と困ったときの対処は[ビルド手順](Docs/BUILD.md)にあります。

## 作り方

コード、画像の確認、計測、文書は、[Claude Code](https://claude.com/claude-code) が仕様書 [MASTER_SPEC.md](MASTER_SPEC.md) に沿って作りました。実機で撮った画像を見て、直し、同じ視点で撮り直すことを繰り返しています。その記録は[品質レビュー](Docs/QUALITY_REVIEW.md)に、各工程の状態は[実装状況](Docs/IMPLEMENTATION_STATUS.md)にあります。品質の点数は自己評価で、第三者の認定ではありません。

## 文書

| 文書 | 内容 |
|---|---|
| [技術解説](Docs/TECHNIQUES.md) | 課題、設計、実装、結果、制約 |
| [構成](Docs/ARCHITECTURE.md) | モジュールとデータの流れ |
| [絵コンテ](Docs/STORYBOARD.md) | 7章39カット |
| [ビルド手順](Docs/BUILD.md) | 環境、スクリプト、引数 |
| [品質レビュー](Docs/QUALITY_REVIEW.md) | 改善前後の画像と自己評価 |
| [Web版との比較](Docs/COMPARISON_WEB.md) | 計測の条件と結果 |
| [実装状況](Docs/IMPLEMENTATION_STATUS.md) | 工程ごとの状態と残っている課題 |

## 使っているもの

Unity 6000.6.9f1、HDRP / Core RP 17.6.0、Input System 1.20.1、Burst 2.0.0、Collections 6.6.0、Mathematics 1.4.0、Test Framework 1.8.0。Unityとパッケージには、それぞれの利用条件が適用されます。

大気の計算はSébastien Hillaireの「A Scalable and Production Ready Sky and Atmosphere Rendering Technique」(2020年)、雲の多重散乱の近似はWrenningeら(2013年)の考え方を参考に、独自に実装しました。

## 利用条件

[MITライセンス](LICENSE)です。Copyright (c) 2026 shiraiAtu

著作権表示とライセンス文を残せば、商用も含めて自由に使用、改変、再配布できます。対象は、このリポジトリのコード、文書、画像と、書き出した映像、合成した音楽です。Unity本体とパッケージ、配布ZIPに含まれるUnityの実行ファイルは対象外で、それぞれの利用条件に従います。
