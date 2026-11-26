# SESSIONS — ไฟล์จดงานกลางของทุกเซสชัน Claude

กติกา: ก่อนแก้ไฟล์ในโปรเจกต์ ให้อ่านไฟล์นี้ก่อน ถ้ามีเซสชันอื่นจดว่ากำลังแก้ไฟล์เดียวกัน ให้ถามปืนก่อน
เริ่มงาน = เพิ่มบรรทัดในตาราง "กำลังทำ" / เสร็จ = ย้ายไป "เสร็จแล้ว"
ไม่สั่ง git ที่เขียนไฟล์ (commit / pull / stash) จากเซสชัน Claude ให้ปืน commit เอง

## กำลังทำ

| เซสชัน | งาน | ไฟล์ที่แตะ | เริ่ม |
|---|---|---|---|

## เสร็จแล้ว

| ใส่เสียงเอฟเฟกต์ + BGM (SfxManager ใหม่ สุ่มไฟล์เมื่อมีหลายอัน / BGM เกม = BGM 1, หน้าเลือกด่าน = BGM5 ดัง 25%) | ทั้งเกม | `SfxManager.cs` (ใหม่), `Resources/CastleDefense/Audio/*` (28 ไฟล์), จุดเรียกเสียงใน `Zombie.cs`, `Soldier.cs`, `Arrow.cs`, `CombatVfx.cs`, `Door.cs`, `Economy.cs`, `Bell.cs`, `WaveManager.cs`, `Castle.cs`, `DummySkill.cs`, `Level5/Barrack.cs`, `Level5/BarrackSkills.cs` | 2026-11-26 (แก้โค้ดแล้ว ปืนเทสเอง) |
| แก้ซอมบี้เดินทะลุประตู (วัดระยะถึงบานประตูทั้งบาน ไม่ใช่แค่จุดกลาง) | ทั้งเกม | `Door.cs` (BlockPointFor()), `Zombie.cs` | 2026-11-26 (แก้โค้ดแล้ว ปืนเทสเอง) |
| สร้างบาร์แลกได้เฉพาะสายที่พายูนิตมา (Archer=Arrow / Frost Archer=Frost / Bomber=Bomb) | ด่าน 2-4 | `Level5/BarrackSpot.cs`, `Level5/BarracksController.cs` | 2026-11-26 (แก้โค้ดแล้ว ปืนเทสเอง) |
| Frost สกิลแค่ทำให้ช้า (ไม่แช่แข็ง) + ทุ่นระเบิดเบาลงแต่สตัน | ด่าน 2-4 | `Zombie.cs` (Stun()), `Level5/Barrack.cs`, `Level5/BarrackSkills.cs` | 2026-11-26 (แก้โค้ดแล้ว ปืนเทสเอง) |
| จัดด่านใหม่: ทุกด่านใช้แมพใหม่ (ซีน Level5) / ด่าน 1 ทหาร / ด่าน 2 บาร์แลก Arrow + Archer / ด่าน 3 wave เดิม + ปลดล็อก Frost, Bomber, S Soldier, บาร์แลกครบ / ด่าน 4 = ด่าน 5 เดิม / เอา Endless + ด่านบ้านติดเชื้อออก | ทั้งเกม | `LevelData.cs`, `LoadoutScreen.cs`, `Economy.cs`, `Level4/LevelSceneTag.cs`, `Level5/BarrackSpot.cs`, `Level5/BarracksController.cs`, `Editor/AutoOpenMainScene.cs`, `ProjectSettings/EditorBuildSettings.asset` (Level5 เป็นซีนแรก) | 2026-11-26 (แก้โค้ดแล้ว ปืนเทสเอง) |
| วงระยะโจมตีตอนเลือกบาร์แลก (ยกขึ้นระดับพื้นทาง + เส้นหนา) | UI | `UnitPanel.cs` | 2026-11-26 (แก้โค้ดแล้ว ปืนเทสเอง) |
| แผงบาร์แลก: ค่าตอนนี้เลขแดง / หลังอัปเกรดเลขเขียว | UI | `UnitPanel.cs`, `Level5/Barrack.cs` | 2026-11-26 (แก้โค้ดแล้ว ปืนเทสเอง) |
| แผงบาร์แลก: ข้อความเป็นข้อๆ อ่านง่าย + กันตัวอักษรล้นกรอบ (ย่ออัตโนมัติ) | UI | `UnitPanel.cs`, `Level5/Barrack.cs` | 2026-11-26 (แก้โค้ดแล้ว ปืนเทสเอง) |
| อัปเกรดบาร์แลกย้ายไปแผงขวาบนแบบเดียวกับนักธนู (คลิกบาร์แลก = เลือก) | ด่าน 5 | `UnitSelection.cs`, `UnitPanel.cs`, `Level5/Barrack.cs`, `Level5/BarracksController.cs` | 2026-11-26 (แก้โค้ดแล้ว ปืนเทสเอง) |
| บาลานซ์บาร์แลก + สถานะเปราะ (Frost) + อัปเกรดบาร์แลก 3 ขั้น | ด่าน 5 | `Level5/Barrack.cs`, `Level5/BarrackSkills.cs`, `Level5/BarracksController.cs`, `Health.cs` (MakeVulnerable()), `Arrow.cs` (WithBrittle()) | 2026-11-26 (แก้โค้ดแล้ว ปืนเทสเอง) |
| แก้บั๊กซอมบี้เดินวน (ด่าน 5 หลังกดกระดิ่ง) | ด่าน 5 | `Zombie.cs` (WalkPoint() ใช้จุดเริ่มเส้นทางแทนตำแหน่งปัจจุบัน) | 2026-11-26 (แก้โค้ดแล้ว รอ Unity compile) |
| Level5 รอบ 3 (โมเดลบาร์แลก 3 แบบ + ยูนิตยืนบนหอ + Frost Archer เสื้อฟ้าผมเหลือง + ชั้นวางหอก + ปราสาทใหม่ + วงล้อแบบเรียบ + ราคา/บาลานซ์ + Bomb ยิงอัตโนมัติ) | ด่าน 5 | `Level5/*`, `Editor/Level5Builder.cs`, `ArcherPlacer.cs` (สี Frost Archer + กำแพงแยกด้าน), `UnitLook.cs` (ใหม่), `LaneMap.cs` + `PathNode.cs` (ความกว้างทางแยกช่วง), `Zombie.cs` (เดินเยื้องเมื่อทางกว้าง), `DummySkill.cs`, `NewModels/Level5/*`, ซีน Level5 / Blender: export อย่างเดียว ไม่เซฟ .blend | 2026-11-26 (เสร็จ เทสเล่นแล้ว) |
| ปุ่มสกิลไม่มีขอบดำ (แถบชาร์จเต็มกรอบ) | UI | `UiTheme.cs` (เพิ่ม ChargeFill()), `HudBar.cs` (ปุ่มสกิล S Soldier), `Level5/BarracksController.cs` | 2026-11-25 (แก้โค้ดเสร็จ รอ Unity compile) |
| Level5 รอบ 2 (ไอคอนสกิล + ปุ่มสกิลแบบ S Soldier + ลิมิตบาร์แลก 2 + Bomb แบบทุ่นระเบิด + Frost 2 ชาร์จ + ปรับบาลานซ์ Arrow) | ด่าน 5 | `Level5/*`, `Resources/CastleDefense/UI/Final/skill_*.png` | 2026-11-25 (เสร็จ เทสเล่นแล้ว) |
| Level5 (แมพขยายจาก Blender + บาร์แลก 3 แบบ + บัลลังก์/ราชา) + S Soldier cap 1 | ด่าน 5 | ไฟล์ใหม่: `Assets/Scripts/CastleDefense/Level5/*`, `Editor/Level5Builder.cs`, ซีน `Assets/Scenes/Level5.unity`, โมเดล `Assets/NewModels/Level5/*` / แก้เพิ่มเล็กน้อย: `LevelData.cs`, `WaveManager.cs`, `LoadoutScreen.cs`, `SoldierManager.cs` (eliteLimit), `GameUI.cs`, `Economy.cs`, `PauseMenu.cs`, `Level4/LevelSceneTag.cs`, `HudBar.cs`, `ShopUI.cs`, `UnitBar.cs`, `NewModels/Rigged/King.fbx.meta` (สีทองของราชา) / Blender: `ZombieStrikeMap.blend` (ใส่ไม้ให้บาร์แลก + บัลลังก์) | 2026-11-25 (เสร็จ เทสเล่นแล้ว 2026-11-25) |
| Level4 (แมพใหม่ + บ้านติดเชื้อ + ช่องสร้างตึก) | ด่าน 4 | ไฟล์ใหม่: `Assets/Scripts/CastleDefense/Level4/*`, `Editor/Level4Builder.cs`, ซีน `Assets/Scenes/Level4.unity` (สร้างจากเมนู) / แก้เพิ่มเล็กน้อย: `LevelData.cs`, `WaveManager.cs`, `LoadoutScreen.cs`, `Soldier.cs`, `SoldierManager.cs`, `Archer.cs`, `ArcherPlacer.cs` | 2026-11-19 (ปืนยืนยันว่าเสร็จ 2026-11-25) |

## หมายเหตุ

- `SampleScene.unity` ไม่ถูกแก้โดยงาน Level4 (ด่าน 4 อยู่ในซีนแยก `Level4.unity`)
