# IMPLEMENTATION STATUS

最終更新: 2026-12-23。再開時は MASTER_SPEC.md と本書を最初に読むこと。

## 進捗

| Phase | 状態 | 内容 |
|---:|---|---|
| 0 | Partial | 環境調査とAPI確認のみ完了。manifest / ProjectVersion / .gitignore を配置。Unityは本プロジェクトで未起動、パッケージ解決・doctor.ps1・最小Playerビルドは未実施 |
| 1–10 | Not started | コード、描画画像、ビルド、計測値、リリースは存在しない |

## 確認済みの環境

- Unity 6000.6.9f1、Unity CLI 1.0.1、同梱 HDRP / Core RP 17.6.0
- Windows向けPlayerはMonoのみ(IL2CPPのVariationなし)
- RTX 2060 6GB(driver 621.47)、i7-9750H、RAM 15.8GB、空き C: 50GB / D: 164GB
- git / python / node あり。gh と ffmpeg はPATHに見つからない
- github.com/kumi0708/unity-missile-circus は未認証APIで404(未作成、または非公開)
- git credential helper は manager。Unity CLI に `unity vcs` と `projects create --vcs github` がある(GitHub用途のhelpは未確認)

## 確認済みのAPI(HDRP 17.6.0のソースを参照)

- `HDRenderPipelineAsset.currentPlatformRenderPipelineSettings` は get/set とも public
- CustomPassInjectionPoint: BeforeRendering / AfterOpaqueDepthAndNormal / AfterOpaqueColor / AfterOpaqueAndSky / BeforePreRefraction / BeforeTransparent / BeforePostProcess / AfterPostProcess
- `CustomPassContext` から color / depth / normal / motion vector の各バッファを取得できる
- `HDCamera.GetOrCreate(camera).Reset()` でTAA等の履歴を破棄できる(カット・シーク用)
- `SkyRenderer` / `SkySettings` は継承可能。GradientSky が最小の実例
- `GPUSort` は public だがバイトニック方式で、要素数をCPU側で渡す

## 設計方針(未実装・未検証)

1. **時刻評価**: 全状態を demoTime から計算。軌跡は生存区間だけを約30Hzで保持し、煙は (trackId, k) からGPUで導出する。
2. **雲と煙の統合**: 雲をレイマーチし、累積散乱 S(z) と透過率 T(z) を奥行き別に保存。奥から順に描く煙粒子は premultiplied で `a*S(z) + T(z)*a*L` を出力し、前後関係を合わせる。
3. **煙**: チャンク単位の展開→カリング/LOD→深度ソート→Indirect描画。起動時に生成する6方向ライティングアトラスと、太陽方向の低解像度遮蔽ボリュームで陰影を付ける。
4. **TAA対策**: 煙・雲の代表深度からモーションベクトルを書き込む。
5. **大気**: 透過率/多重散乱/スカイビューLUTを自作し、独自SkyRendererで環境光にも反映。上昇章はカメラ高度の関数で演出する。
6. **セル画調**: 同じ状態を使い、専用材質と深度・法線アウトラインで描く。
7. **音**: C#で合成したWAVをEditorで生成する。
8. **UI**: UI Toolkitをコード生成。日本語はOSフォントを動的に参照する。
9. **反復速度**: `-batchmode` の常駐Editorがコマンドファイルを監視し、再読込・撮影・ビルドを行う。完成判定は実GPUのPlayerで行う。

## 次の作業

1. Editor/Setup.cs(HDRPアセット、Player設定、Scene生成)と Scripts/doctor.ps1、setup.ps1、build.ps1 を作る。
2. Unityを初回起動してパッケージを解決し、packages-lock.json を確定する。
3. 最小Playerをビルドして実GPUで起動し、PNGを1枚保存する(Phase 0のゲート)。
4. 常駐Editorの撮影ループを作り、Phase 1へ進む。
5. 公開時のリポジトリ作成手段(Unity CLIのvcs、またはユーザーによる作成)を決める。

## 運用メモ

- MCPツールは使わない(仕様 第2章)。冒頭に進捗表示用のMCPツールを1回だけ呼んだ。以後は不使用。
- Libraryなど巨大フォルダの再帰走査は遅い。独立した処理は並列で実行する。
