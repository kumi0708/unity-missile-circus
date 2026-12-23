# 構成

[README](../README.md) | [技術解説](TECHNIQUES.md) | [ビルド手順](BUILD.md)

作品のすべての状態は「時刻 t の関数」です。前のフレームの結果を積み上げないので、停止、逆再生、任意の時刻への移動が同じ仕組みで動きます。この文書は、その前提でコードをどう分けたかを説明します。

## 全体の流れ(概念図)

```mermaid
flowchart LR
  subgraph 起動時に1回
    S[Score<br>軌道・機体・爆発・光] --> D[(ShowData<br>不変)]
    N[NoiseGen<br>雲と波のノイズ] --> T[(3D / 2D テクスチャ)]
    P[SmokeAtlas<br>煙の6方向陰影] --> T
    A[Composer + SynthJob<br>音楽と効果音] --> W[(PCM)]
  end
  subgraph 毎フレーム
    C[DemoClock<br>時刻 t] --> E[DemoWorld.Evaluate]
    D --> E
    E --> G[Compute<br>空・雲の遮蔽・煙]
    T --> G
    G --> H[HDRP 不透明描画]
    H --> M[CircusPass<br>雲・海・煙・光の合成]
    M --> X[HDRP ポスト処理] --> U[UI Toolkit]
    C --> V[AudioDirector]
    W --> V
  end
```

## モジュール

仕様書の役割分担と、実際のクラスの対応です。

| 役割 | 実装 | 内容 |
|---|---|---|
| Bootstrap | [Bootstrap.cs](../Assets/MissileCircus/Runtime/Core/Bootstrap.cs)、[CircusApp.cs](../Assets/MissileCircus/Runtime/Core/CircusApp.cs) | シーンに置く唯一のオブジェクト。残りはすべてコードで作ります。`CircusApp` は毎フレームの順番と、ユーザー操作の入口を持ちます |
| DemoClock | [DemoClock.cs](../Assets/MissileCircus/Runtime/Core/DemoClock.cs) | 倍精度の演出時計。再生、停止、速度、逆再生、コマ送り、ループ |
| DemoDirector | [DemoWorld.cs](../Assets/MissileCircus/Runtime/Core/DemoWorld.cs)、[Look.cs](../Assets/MissileCircus/Runtime/Core/Look.cs) | 時刻から、機体・光・空・露出を決めて描画へ渡します |
| Choreography / EventCache | [Score.cs](../Assets/MissileCircus/Runtime/Choreography/Score.cs)、[Stage.cs](../Assets/MissileCircus/Runtime/Choreography/Stage.cs)、[ShowData.cs](../Assets/MissileCircus/Runtime/Choreography/ShowData.cs)、[CraftPath.cs](../Assets/MissileCircus/Runtime/Choreography/CraftPath.cs)、[TimeWarp.cs](../Assets/MissileCircus/Runtime/Choreography/TimeWarp.cs) | 180秒分の曲線。起動時に1回だけ作り、以後は変更しません |
| GeometryFactory | [MeshBuilder.cs](../Assets/MissileCircus/Runtime/Geometry/MeshBuilder.cs)、[CraftFactory.cs](../Assets/MissileCircus/Runtime/Geometry/CraftFactory.cs) | 断面のロフトと翼型から機体を作ります |
| GpuEffects | [SmokeSystem.cs](../Assets/MissileCircus/Runtime/Rendering/SmokeSystem.cs)、[GlowSystem.cs](../Assets/MissileCircus/Runtime/Rendering/GlowSystem.cs)、[LightForms.cs](../Assets/MissileCircus/Runtime/Rendering/LightForms.cs) | 煙、爆発、火花、推進光、光の帯 |
| Atmosphere | [SkySystem.cs](../Assets/MissileCircus/Runtime/Atmosphere/SkySystem.cs)、[CircusSky.cs](../Assets/MissileCircus/Runtime/Atmosphere/CircusSky.cs) | 大気、雲、海。HDRPの環境光も同じ表から作ります |
| StyleRenderer | [CraftRenderer.cs](../Assets/MissileCircus/Runtime/Rendering/CraftRenderer.cs)、[PostStack.cs](../Assets/MissileCircus/Runtime/Rendering/PostStack.cs)、[Shaders](../Assets/MissileCircus/Shaders) | シネマとセル画。演出データは共通で、陰影だけが変わります |
| CameraDirector | [ShotList.cs](../Assets/MissileCircus/Runtime/Cameras/ShotList.cs)、[CameraRig.cs](../Assets/MissileCircus/Runtime/Cameras/CameraRig.cs) | 映像のカット割りと、6種類の視点 |
| AudioDirector | [Composer.cs](../Assets/MissileCircus/Runtime/Audio/Composer.cs)、[Synth.cs](../Assets/MissileCircus/Runtime/Audio/Synth.cs)、[SoundBank.cs](../Assets/MissileCircus/Runtime/Audio/SoundBank.cs)、[AudioDirector.cs](../Assets/MissileCircus/Runtime/Audio/AudioDirector.cs) | 72小節の楽譜、シンセ、効果音、ミックス |
| ExplorerUI | [ExplorerUI.cs](../Assets/MissileCircus/Runtime/UI/ExplorerUI.cs)、[ExplorerUI.Panels.cs](../Assets/MissileCircus/Runtime/UI/ExplorerUI.Panels.cs)、[Timeline.cs](../Assets/MissileCircus/Runtime/UI/Timeline.cs)、[Kit.cs](../Assets/MissileCircus/Runtime/UI/Kit.cs)、[Strings.cs](../Assets/MissileCircus/Runtime/UI/Strings.cs) | 画面、部品、日英の文言 |
| CaptureService | [CaptureService.cs](../Assets/MissileCircus/Runtime/Rendering/CaptureService.cs)、[Automation.cs](../Assets/MissileCircus/Runtime/Diagnostics/Automation.cs) | 写真と自動撮影。黒画像、マゼンタ、NaNを検査します |
| BenchmarkRunner | [BenchmarkRunner.cs](../Assets/MissileCircus/Runtime/Diagnostics/BenchmarkRunner.cs)、[SoakRunner.cs](../Assets/MissileCircus/Runtime/Diagnostics/SoakRunner.cs)、[FrameMeter.cs](../Assets/MissileCircus/Runtime/Diagnostics/FrameMeter.cs) | 計測、連続動作の確認、画面左上のFPS |
| EditorAutomation | [Editor](../Assets/MissileCircus/Editor) | プロジェクト設定、生成、検査、ビルド |
| Tests | [Tests](../Assets/MissileCircus/Tests)、[SelfTest.cs](../Assets/MissileCircus/Runtime/Diagnostics/SelfTest.cs) | EditMode、PlayMode、Player内の自己テスト |

`Runtime` は `Editor` を参照しません。アセンブリ定義で分けています。

## 1フレームの順番

1. **入力** — `InputRouter` がキーボードとゲームパッドを、UIがポインターを受けます。どちらも `CircusApp` の同じメソッドを呼びます。
2. **時計** — `DemoClock.Tick` が時刻を進めます。連続でない移動があると `Epoch` が増えます。
3. **評価** — `DemoWorld.Evaluate(t)` が光の設定と演出時刻を求めます。スローモーションは `TimeWarp` の変換表で表します。
4. **カメラ** — `CameraRig` が視点を決めます。こちらは実時間で動くので、停止中も操作できます。
5. **描画前の計算** — `DemoWorld.BeforeRender` が、空の表、雲の遮蔽、煙の粒子とソート、太陽光のクッキーを1本のコマンドバッファで実行します。
6. **HDRP** — 不透明の機体を描きます。続く `BeforePostProcess` で `CircusPass` が雲、海、空気、煙、光を合成し、モーションベクトルを書き直します。
7. **音** — `AudioDirector` が時計の位置を音声スレッドへ渡します。

履歴を使うのは、雲の時間合成とTAAだけです。`Epoch` の変化かカットの切り替わりで履歴を捨てます。

## GPUに置くデータ

| 名前 | 形 | 中身 |
|---|---|---|
| `_Tracks` | 64バイトの構造体 | 1本の軌跡の時刻、寿命、太さ、色、サンプルの範囲 |
| `_Samples` | `float4` | 軌跡の位置と煙の濃さ。1秒あたり約30点 |
| `_Bursts` | 64バイトの構造体 | 爆発1つの位置、時刻、大きさ、種類 |
| `_Chunks` | `uint2` | この時刻に生きている煙の、32粒ごとの番号 |
| `_Puffs`、`_Keys` | 64バイト、4バイト | 展開した粒子と、18ビットの深度キー |
| `MCGlobals` | 定数バッファ | カメラ、太陽、雲、煙の設定。C#の [CircusGlobals](../Assets/MissileCircus/Runtime/Rendering/CircusGlobals.cs) と同じ並び |

## 依存しているもの

| 種類 | 名前 |
|---|---|
| エンジン | Unity 6000.6.9f1、HDRP / Core RP 17.6.0 |
| パッケージ | Input System 1.20.1、Burst 2.0.0、Collections 6.6.0、Mathematics 1.4.0、Test Framework 1.8.0 |
| 外部のアート素材 | なし(`Validation.ForeignFiles` が毎回検査します) |

フォントはファイルを同梱せず、Windowsに入っている書体を実行時に参照します。
