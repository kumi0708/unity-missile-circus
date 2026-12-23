# IMPLEMENTATION STATUS

最終更新: 2026-12-24。再開するときは [MASTER_SPEC.md](../MASTER_SPEC.md) と本書を最初に読んでください。

## フェーズの状態

| Phase | 状態 | 完了の根拠 |
|---:|---|---|
| 0 環境とプロジェクト | Done | `Scripts/doctor.ps1`、`setup.ps1`、`build.ps1`。実GPUのPlayerで描画を確認 |
| 1 時刻評価、カメラ、撮影 | Done | [DemoClock](../Assets/MissileCircus/Runtime/Core/DemoClock.cs)、[CameraRig](../Assets/MissileCircus/Runtime/Cameras/CameraRig.cs)、[CaptureService](../Assets/MissileCircus/Runtime/Rendering/CaptureService.cs)。[同時刻の比較](Images/41_time_control.jpg) |
| 2 機体、材質、雲海 | Done | [5種類の機体](Images/31_crafts.jpg)、[接写](Images/32_craft_close.jpg)、[4方向からの雲](Images/61_clouds.jpg) |
| 3 軌跡、GPU煙、光、爆発 | Done | [合成の各層](Images/50_smoke_layers.jpg)、[爆発](Images/51_burst.jpg) |
| 4 雲と煙の統合、セル画調 | Done | [同時刻、同視点の2つの画風](Images/20_styles.jpg) |
| 5 180秒の演出 | Done | 7章39カット。[STORYBOARD](STORYBOARD.md)、[7章の画面](Images/03_chapters.jpg)、公式映像 |
| 6 音楽と効果音 | Done | 起動時に合成。ピーク、クリップ、同期はテストと計測で確認 |
| 7 FILM / EXPLORE / STUDIO | Done | [FILM](Images/70_ui_film.jpg)、[EXPLORE](Images/71_ui_explore.jpg)、[STUDIO](Images/72_ui_studio.jpg) |
| 8 設定、写真、日英、入力 | Done | [写真モード](Images/74_ui_photo.jpg)。Player内の自己テスト50項目 |
| 9 最適化、長時間、比較 | Partial | [TECHNIQUES](TECHNIQUES.md) の実測、[COMPARISON_WEB](COMPARISON_WEB.md) |
| 10 配布と公開 | Done | [Release v1.0.0](https://github.com/kumi0708/unity-missile-circus/releases/tag/v1.0.0)。公開されたZIPをダウンロードし、SHA256の一致を確認 |

## 検証の結果

コミット `8c4ec3d` のビルドで確認した結果です。

| 確認 | 結果 |
|---|---|
| EditModeテスト | 85件すべて合格 |
| PlayModeテスト | 9件すべて合格 |
| 実機の自己テスト(Release) | 50項目すべて合格 |
| 全編の書き出し | 10,800コマ、180秒、1080p60、音声つき。カットの直後のコマも画像で確認 |
| 画面サイズ | 1280×720、1920×1080、2560×1440、3840×2160、3440×1440で、重なりとはみ出しがないことを画像で確認 |
| 8K写真 | GeForce RTX 2060 6GBで保存できることを確認 |
| 新しくcloneした環境 | READMEの手順だけで、セットアップ(約8分)とビルド(約14分)が完了。77秒の画面も同じ |
| 公開されたリポジトリ | 全ファイルが手元と一致。文書の相対リンクと画像に欠けなし |
| 毎フレームのメモリ確保 | Developmentビルドで536バイト(計測の記録処理を含む) |

品質の自己評価と改善の記録は [QUALITY_REVIEW](QUALITY_REVIEW.md) にあります。

## 環境

- Windows 11、NVIDIA GeForce RTX 2060 6GB(ノート用、driver 621.47)、Core i7-9750H、RAM 16GB
- Unity 6000.6.9f1、HDRP / Core RP 17.6.0、Unity CLI 1.0.1、スクリプトはMono
- 詳細は `Scripts/doctor.ps1` が `Reports/environment.json` に書き出します

## 仕様との違いと、その理由

| 項目 | 実装 | 理由 |
|---|---|---|
| 音声 | WAVを同梱せず、起動時にBurstで合成 | 配布物を小さく保ち、生成の過程をそのまま動かすため。再生を先に押したときは、合成の完了を待って始まる |
| 雲、煙、光 | HDRPの体積雲とVFX Graphを使わず、Custom PassとComputeで自作 | 雲と煙の前後関係、同じ時刻への復帰、任意時刻からの評価を両立するため |
| Scripting Backend | Mono | 導入済みのUnityにWindows用IL2CPPが含まれていないため |
| 日本語の書体 | OSの書体を参照 | 外部のフォントを同梱しない方針のため |

## 未達と既知の制約

| 項目 | 状態 | 内容 |
|---|---|---|
| 音の聴感 | Partial | 振幅、クリップ、同期、章ごとの音量は計測済み。AIは音を聴けないため、音楽としての評価は未確認 |
| ほかのGPU | Not started | 確認したのはGeForce RTX 2060 6GBの1台だけ |
| 実物のゲームパッド | Partial | 仮想の機器を使った自己テストは合格。実物では未確認 |
| 性能の計測 | Partial | 画質「高」の1080pは計測済み。ほかの画質と解像度は計測中 |
| 30分の連続動作 | Not started | `--demo-soak` で確認する予定 |
| VRAM使用量 | N/A | Releaseビルドでは、Unityの公開APIから取得できない |
| IL2CPP | Not started | 部品が入っていないためMonoでビルド |
| Unreal Engine 5との比較 | N/A | 計測していない |

## 作業の再開

1. `Scripts/doctor.ps1` で環境を確認します。
2. 開発中は `bash Scripts/dev.sh start` でバッチ動作のUnityを常駐させ、`dev.sh refresh`、`dev.sh call "Preview.Shot|t=77 w=1280 h=720"`、`dev.sh build Release` を使います。終了は `dev.sh quit` です。
3. 完成の判定は、必ずビルドしたPlayerの画像と計測で行います。

## 運用の記録

- 開発の手順と画面操作は、コマンドラインとEditor APIだけで行いました。
- MCPツールは使っていません。例外は、着手時に進捗表示用のものを1回呼んだことです。その後は使っていません。
- 外部のモデル、画像、音源、アニメーションは使っていません。`Validation.ValidateProject` が毎回検査します。
