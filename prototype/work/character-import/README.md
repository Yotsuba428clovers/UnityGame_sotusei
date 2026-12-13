# オリジナルキャラクター：Unity取り込み用の試作

- 元シーン候補：`E:\個人開発\main_chara_rig.mb`（Maya 2024）。元データと開いているMayaには変更なし。
- `OriginalCharacter_Preview.fbx`：`charactor` 以下のメッシュと `rig/jnt_org` の変形用ボーンのみ。スキン、ブレンドシェイプ出力を有効化。操作コントローラー、カメラ、ライト、アニメーションは出力していない。
- 同名の `.meta` は、Unity 2022.3.0f1 で検証済みの Humanoid / Create From This Model 設定。ゲームに入れる際は FBX とセットでコピーする。現在は `Assets` の外なのでゲームの主人公は変わらない。
- Unityで49個のスキン付きメッシュ（全49個がボーン参照あり）と有効なHumanoid Avatarを確認。既存のUnityChan走り・Cross Cutを一時プロジェクトで再生し、足・手の変位を確認。実際の操作、武器位置、髪や服の動き、顔、画面上の見た目は未確認。
- Mayaのビューポート用マテリアルはUnity用に割り当て直す。 `Textures` はその作業用のベースカラー候補（色や透過の見え方は要確認）。

| FBXのマテリアルスロット | ベースカラー候補 |
| --- | --- |
| skin | ice_skin_BC.png |
| hair | ice_hair_BC.png |
| cloth | ice_cloth_BC.png |
| attachment | ice_attachement_BC.png |
| blade | blade_low_lambert1_BaseColor.png |

## 次にMayaから書き出す場合

1. 元シーンを保存し、キャラのメッシュと変形用ボーンだけを選ぶ。この候補シーンでは `charactor` と `rig > jnt_org`。
2. **ファイル → 選択項目の書き出し → FBX**。Skins をオン、Blend Shapes は表情を持ち込む場合にオン。モデル本体ではアニメーション、制御リグ、Constraints、カメラ、ライトは含めない。単位cm、Y-upのまま。
3. Mayaで作った動きも使う場合は、そのクリップだけ別FBXへ。変形用ボーンへベイクしてから出力する。
4. UnityでRigをHumanoidに設定し、Avatarを確認。旧主人公のPrefabを直接上書きせず、プレビュー用Prefabで大きさ・足元・向き・武器位置・カメラを合わせる。

公式手順: [Maya 2024のFBX書き出し](https://help.autodesk.com/cloudhelp/2024/ENU/Maya-Interoperability/files/GUID-C64CFD18-517C-47A2-9E5D-489EC5D6480C.htm)、[Unity 2022.3のRig設定](https://docs.unity3d.com/ja/2022.3/Manual/FBXImporter-Rig.html)。
