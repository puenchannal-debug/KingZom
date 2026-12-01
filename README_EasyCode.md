# pongpatandfriends — Easy Code Data Structure

โปรเจกต์นี้ก๊อปมาจาก `pongpatandfriends` (เกม KingZom ตัวเต็ม ทุกด่าน) แล้วเขียนโค้ดแกนเกมใหม่ให้ง่ายแบบเดียวกับ `KingZom_Refactor`
ตัวเดิมไม่ถูกแตะ ส่วน repo ของเพื่อน (JJenkoo/pongpatandfriends) ไม่ได้ก๊อป `.git` มาด้วย จึงไม่ผูกกัน

- ทุกด่านยังเล่นได้เหมือนเดิม: ด่าน 1, 2, 3 และด่าน 4 (ซีน Level5)
- ชื่อตัวแปรที่ฉากกับ prefab ใช้อยู่ไม่ถูกเปลี่ยน
- คอมไพล์ผ่านกับ Unity 6000.6.2f1 แล้ว ทั้งสคริปต์เกมและสคริปต์ Editor

## แก้ 8 ไฟล์ (ใน `Assets/Scripts/CastleDefense/`)

| ไฟล์ | ของเดิม | ของใหม่ | ทำไม |
|---|---|---|---|
| PathNode.cs | หาทางด้วย Dijkstra ใช้ `Dictionary` 2 ตัว + `HashSet` + `List` | **BFS** ใช้ `Queue<PathNode>` + `Dictionary<PathNode, PathNode>` (มาจากไหน) | ง่ายกว่ามาก ได้ทางเดียวกันทุกจุดเกิดในด่านที่เล่นจริง (เช็คแล้ว) |
| WaveManager.cs | เช็คเคลียร์ wave ทุกเฟรมด้วยการวนดูซอมบี้ทุกตัว + `List<int>` | `Dictionary<int,int> aliveByWave` + `HashSet<int> fullySpawned` + event OnDied | แบบเดียวกับ KingZom_Refactor: นับ +1 ตอนเกิด −1 ตอนตาย เหลือ 0 และปล่อยครบ = เคลียร์ |
| WaveManager.cs | ทางเดินเก็บเป็น `List<Vector3>` | `Dictionary<PathNode, Vector3[]> pathOf` (จุดเกิด → ทาง) | จำนวนจุดตายตัว → Array |
| WaveManager.cs | มีโหมด Endless (สุ่มประตู, สูตร 15 + n) | ตัดออก | โหมดนี้ถูกเอาออกจากหน้าเลือกด่านแล้ว |
| Zombie.cs | `List<Vector3> path` | `Vector3[] path` + `Target` | เส้นทางได้มาครั้งเดียว ไม่เพิ่มไม่ลด |
| Zombie.cs / Soldier.cs | ลงทะเบียนเป้ากับ Engagement ทุกเฟรม | แค่ตั้ง `Target` | ให้ Engagement วนดูเองได้ |
| Engagement.cs | `Dictionary<Component, List<Component>>` จดว่าใครตีใคร | วนดู `Soldier.All` / `Zombie.All` ว่าใครมี Target เดียวกัน | คนรุมแต่ละเป้ามีไม่กี่ตัว ไม่ต้องจด |
| LaneMap.cs | `HashSet<(PathNode,PathNode)>` กันเส้นซ้ำ | ใส่ซ้ำได้เลย | เส้นซ้ำไม่ทำให้ผลเปลี่ยน |
| SoldierManager.cs | `Dictionary<UnitKind, List<Soldier>>` × 2 + `Dictionary<UnitKind,int>` | `List<Soldier> reserve` / `deployed` + `int[] nextId` | ทหารรวมทุกประเภทไม่เกินประมาณ 13 ตัว วนนับตาม `kind` ได้เลย |
| Bell.cs | ทางล่อใหม่เป็น `List<Vector3>` | `Vector3[] newPath` | ขนาดรู้ล่วงหน้า (จุดที่เหลือของ lureChain) |

## Data Structure ที่เหลือในแกนเกม

- **Array:** `spawnPoints`, `WaveDef[]` ของแต่ละด่าน, `routes`, `lureChain`, `path` ของซอมบี้, `SlotAngles`, `nextId` → ของที่จำนวนตายตัว
- **List:** `Zombie.All`, `Soldier.All`, `Door.All`, `Bell.All`, `reserve`, `deployed`, `neighbors`, `UpcomingGates` → ของที่เพิ่มลดระหว่างเล่น
- **Dictionary:** `aliveByWave` (เลข wave → ซอมบี้ที่เหลือ), `pathOf` (จุดเกิด → ทาง), `cameFrom` ใน FindPath() → จับคู่ key กับ value
- **HashSet:** `fullySpawned`, `lured` → เก็บของไม่ซ้ำ ถามว่ามีไหมได้ทันที
- **Queue:** คิวซอมบี้ที่รอปล่อยใน RunLevelWave(), คิวจุดที่รอดูใน FindPath() → เข้าก่อนออกก่อน

## ข้อสังเกต

- ทหารยังใช้ `List<Vector3>` เป็นเส้นทาง (`Deploy()`, `RoutePath()`) เพราะระบบ BomberDeploy, SendRoutes และบ้านด่าน 4 ส่งเส้นทางแบบ List มาหลายจุด ถ้าเปลี่ยนต้องแก้หลายไฟล์ เลยคงไว้
- ซีน `Level4` (แมพบ้านติดเชื้อ) **ไม่ได้ใช้แล้วในเกม** ในแมพนั้น BFS เลือกทางจาก `Spawn_TopMid` ต่างจาก Dijkstra (ไปประตูขวาแทนประตูบนขวา) ถ้าจะกลับมาใช้ซีนนี้ ต้องเช็คตรงนี้
- ไฟล์ UI และเครื่องมือ Editor ไม่ได้แก้ (ไม่ใช่แกนเกม)
- เปิดโปรเจกต์ครั้งแรก Unity จะสร้างโฟลเดอร์ `Library` ใหม่ ใช้เวลาหลายนาที
