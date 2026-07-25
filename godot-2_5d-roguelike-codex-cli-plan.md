# Godot 2.5D 俯视角 Roguelike RPG 实施计划

> 用途：交给 Codex CLI 分阶段执行  
> 项目状态：绿地项目，当前目录尚无 Godot 工程或 Git 仓库  
> 已验证环境：Godot `4.7.1.stable.official.a13da4feb` 可通过 `godot` 命令调用，但当前未检测到 `dotnet`；开始 Phase 0 前必须安装 64 位 .NET SDK，并确认使用 Godot 的 .NET 版本  
> 更新日期：2026-07-25

## 1. 项目目标

制作一款单人、离线、实时战斗的 2.5D 俯视角 Roguelike RPG：

- 世界、角色、碰撞、导航和特效均使用 Godot 3D 系统。
- 固定斜俯视镜头营造近似 2D 的画面表现。
- 角色只在 XZ 平面移动，Y 轴仅用于高度、台阶和视觉表现。
- 同时支持键盘鼠标与常见手柄，并允许游戏过程中无缝切换。
- 地牢由手工制作的 3D 房间模板随机连接，而不是随机生成全部几何体。
- 首个完整版本包含一局 10 至 15 分钟的可重复游玩流程。

## 2. 已锁定的技术决策

| 项目 | 决策 |
|---|---|
| 引擎 | Godot 4.7.1 .NET 版本 |
| 语言 | C#，目标框架至少为 .NET 8 |
| 渲染空间 | 完整 3D |
| 玩法平面 | XZ 平面，Y 轴向上 |
| 镜头 | 固定角度 `Camera3D`，默认正交投影 |
| 战斗 | 实时战斗 |
| 输入 | 键鼠与手柄共享 InputMap actions |
| 玩家节点 | `CharacterBody3D` |
| 敌人导航 | `NavigationRegion3D` + `NavigationAgent3D` |
| 角色资产 | Blender 制作，优先导出 `.glb` |
| 地图生成 | 带连接点的手工房间 `PackedScene` 随机组合 |
| UI | Godot `Control` 节点 |
| 数据定义 | 自定义 `Resource`，实例保存为 `.tres` |
| 测试 | 自包含的 headless 测试运行器，不依赖第三方插件 |
| 首发平台 | macOS 与 Windows |

### C# 开发前置条件

- 安装 Godot 4.7.1 的 .NET 版本，不能使用仅支持 GDScript 的标准版本。
- 安装与系统架构一致的 64 位 .NET SDK；最低使用 .NET 8，优先选择 Godot 官方兼容的最新稳定 SDK。
- `dotnet --version`、`dotnet build` 和 Godot `--build-solutions` 必须在 Phase 0 通过。
- Godot 生成的 `.sln` 和 `.csproj` 必须提交版本控制，`.godot/mono/` 和其他 `.godot/` 内容必须忽略。
- 初次 NuGet restore 可以访问官方 NuGet 源以取得 `Godot.NET.Sdk`；不得未经确认加入其他 NuGet 包。
- 首发仍限定为 macOS 和 Windows。Godot 4 的 C# 项目不以 Web 导出为目标。

### 默认视觉参数

这些参数不是永久约束，但首个垂直切片必须统一使用：

- 设计分辨率：1280×720，16:9。
- 镜头水平旋转：45°。
- 镜头向下倾斜：约 50°，实际以可读性调整。
- 正交尺寸：先以一个完整战斗房间可见为准。
- 风格：低多边形或卡通渲染，清晰轮廓、明显投影、有限材质数量。
- 初期全部使用灰盒几何体，玩法通过验收后再导入正式模型。

## 3. 产品范围

### 3.1 垂直切片

垂直切片只证明核心战斗成立：

- 一个灰盒战斗房间。
- 一个胶囊体玩家。
- 八方向移动、瞄准、普通攻击和翻滚。
- 键鼠和手柄可在运行中切换。
- 一种近战或远程武器。
- 一种会追踪并攻击玩家的敌人。
- 玩家和敌人的生命、受伤、死亡流程。
- 基础 HUD、命中反馈和暂停菜单。

### 3.2 MVP

垂直切片通过后，再完成：

- 入口、普通战斗、精英、奖励和 Boss 房间。
- 每局随机选择和连接 6 至 10 个房间。
- 3 种武器。
- 5 种普通敌人，其中至少 1 种远程敌人和 1 种控制空间的敌人。
- 1 个 Boss，至少 2 个阶段或 3 种攻击模式。
- 经验值和升级三选一。
- 至少 12 个升级选项。
- 战利品、房间清理、开门、局内推进、死亡和重新开始。
- 一局目标时长 10 至 15 分钟。
- 设置保存，包括音量、手柄震动、摇杆灵敏度和窗口模式。

### 3.3 明确不在首个 MVP 范围内

- 多人游戏、网络同步和在线排行榜。
- 移动端、触屏输入和主机认证。
- Web 导出。
- 自由旋转镜头。
- 跳跃、平台动作或复杂垂直楼层。
- 完整剧情、任务系统和对话树。
- 大规模局外成长、装备锻造和经济系统。
- 程序化生成全部网格或地形。
- Steam SDK、成就、云存档和创意工坊。
- 最终数量的正式模型、动画、音乐和音效。

## 4. 工程结构

Codex CLI 应创建并保持以下结构：

```text
project-root/
├── AGENTS.md
├── README.md
├── project.godot
├── Game.sln
├── Game.csproj
├── icon.svg
├── addons/
├── assets/
│   ├── audio/
│   ├── materials/
│   ├── models/
│   ├── textures/
│   └── ui/
├── data/
│   ├── enemies/
│   ├── rooms/
│   ├── upgrades/
│   └── weapons/
├── scenes/
│   ├── actors/
│   │   ├── enemies/
│   │   └── player/
│   ├── cameras/
│   ├── components/
│   ├── effects/
│   ├── rooms/
│   ├── run/
│   ├── ui/
│   └── weapons/
├── src/
│   ├── Actors/
│   ├── Autoload/
│   │   ├── GameEvents.cs
│   │   ├── InputDeviceManager.cs
│   │   ├── RunManager.cs
│   │   ├── SaveManager.cs
│   │   └── SceneRouter.cs
│   ├── Combat/
│   ├── Generation/
│   ├── Resources/
│   └── Utilities/
└── tests/
    ├── Integration/
    ├── Unit/
    ├── Fixtures/
    ├── RunAll.cs
    └── TestRunner.tscn
```

## 5. 架构约束

### 5.0 C# 代码规范

- 所有挂载到 Godot 节点的类声明为 `public partial class`。
- C# 类名必须与 `.cs` 文件名完全一致。
- Godot C# API、类型和公共成员使用 `PascalCase`；私有字段使用 `_camelCase`。
- 编辑器属性使用 `[Export]`，自定义信号使用 `[Signal]` delegate，并优先通过生成的 C# event 订阅。
- Autoload 必须是正常的 Godot `Node` 生命周期对象；不得用纯静态类替代需要 `_Ready()`、信号或场景树访问的服务。
- Autoload 的节点路径只在初始化时解析一次，之后通过缓存的强类型引用使用。
- 节点引用应缓存；不得在每个物理帧重复使用字符串路径查找节点。
- 高频逻辑中减少 Godot C++ 与 C# 之间不必要的属性读取、字符串和数组封送。
- 启用 nullable reference types；可为空引用必须显式标记和处理。
- 不在玩法代码中使用 `dynamic`。
- 不通过反射实现核心战斗、输入或存档逻辑。
- 项目代码的编译警告必须为零；必要的 warning suppression 要写明原因和最小作用范围。

### 5.1 输入层

游戏逻辑不得直接判断具体按键。所有系统只读取语义化 InputMap action。

必须创建以下 actions：

| Action | 键鼠 | 手柄 |
|---|---|---|
| `move_left` | A | 左摇杆 X- |
| `move_right` | D | 左摇杆 X+ |
| `move_up` | W | 左摇杆 Y- |
| `move_down` | S | 左摇杆 Y+ |
| `aim_left` | 无 | 右摇杆 X- |
| `aim_right` | 无 | 右摇杆 X+ |
| `aim_up` | 无 | 右摇杆 Y- |
| `aim_down` | 无 | 右摇杆 Y+ |
| `primary_attack` | 鼠标左键 | RT / R2 |
| `secondary_attack` | 鼠标右键 | LT / L2 |
| `roll` | Space | B / Circle |
| `interact` | E | A / Cross |
| `active_skill` | Q | RB / R1 |
| `use_item` | F | LB / L1 |
| `pause` | Esc | Menu / Options |

约束：

- 移动和瞄准 actions 的默认死区为 `0.22`。
- `InputDeviceManager` 监听输入事件，并记录最后有效设备类型。
- 设备类型只在有效输入超过死区或按键按下时切换，避免摇杆漂移导致 UI 闪烁。
- UI 通过信号更新键鼠、Xbox 或 PlayStation 图标。
- 玩家控制器只接收标准化的 `move_vector`、`aim_vector` 和动作状态。
- 手柄右摇杆回到死区后保留最后一个有效瞄准方向。
- 第一版不要求运行时改键，但输入层不得阻碍后续增加改键。

### 5.2 摄像机和坐标转换

- 创建 `CameraRig3D`，包含跟随根节点、俯仰节点和 `Camera3D`。
- 摄像机方向固定，不允许玩家旋转。
- 玩家移动方向相对于屏幕，而不是直接使用世界 X/Z 轴。
- 使用摄像机的 `global_basis.x` 作为屏幕右方向。
- 使用摄像机前方向在 XZ 平面的投影作为屏幕上方向。
- 鼠标瞄准通过摄像机射线与玩家高度所在的水平平面求交。
- 鼠标射线不直接依赖敌人或墙体碰撞点，避免准星经过高物体时跳动。
- 手柄右摇杆也使用相同的摄像机基向量转换为世界 XZ 方向。

### 5.3 玩家

建议节点结构：

```text
Player (CharacterBody3D)
├── CollisionShape3D
├── VisualRoot (Node3D)
│   └── PlaceholderMesh / ImportedCharacter
├── AnimationTree
├── WeaponSocket (Marker3D)
├── Hurtbox (Area3D)
├── InteractionDetector (Area3D)
└── StateMachine (Node)
```

首个版本状态：

```text
MOVE
ATTACK
ROLL
HURT
DEAD
```

约束：

- 使用 `_physics_process()` 更新移动和碰撞。
- 所有移动速度使用每秒单位，不与帧率绑定。
- 翻滚有冷却、持续时间和可配置的无敌窗口。
- `VisualRoot` 的朝向可独立于移动方向。
- 碰撞胶囊保持稳定，不随攻击动画改变尺寸。

### 5.4 战斗组件

必须拆分为可复用组件：

- `HealthComponent`：最大生命、当前生命、治疗、伤害、死亡信号。
- `Hitbox3D`：攻击方、伤害数据、命中层、单次攻击去重。
- `Hurtbox3D`：阵营、无敌状态、接收伤害。
- `DamageInfo`：伤害值、来源、方向、击退、标签和暴击信息。
- `StatsComponent`：移动速度、攻击速度、伤害倍率等运行时属性。

战斗规则：

- 同一次攻击不能对同一目标重复结算，除非武器明确允许多段命中。
- 玩家翻滚无敌时，`Hurtbox3D` 拒绝伤害但仍可产生可选视觉反馈。
- 阵营至少包含 `PLAYER`、`ENEMY` 和 `NEUTRAL`。
- 伤害、死亡和命中事件通过信号或 `GameEvents` 广播，UI 不直接读取敌人内部状态。
- 先实现确定性基础伤害，再增加随机暴击。

### 5.5 敌人

敌人基类建议结构：

```text
EnemyBase (CharacterBody3D)
├── CollisionShape3D
├── VisualRoot (Node3D)
├── NavigationAgent3D
├── Hurtbox (Area3D)
├── AttackOrigin (Marker3D)
└── StateMachine (Node)
```

首个敌人状态：

```text
IDLE → CHASE → WINDUP → ATTACK → RECOVER
                    ↘ HURT
任何状态 → DEAD
```

要求：

- 攻击必须有明显前摇、伤害窗口和后摇。
- 路径更新有节流，不应每帧重新计算完整路径。
- 房间实例化后，等待 NavigationServer 同步至少一个物理帧，再发起首次路径查询。
- 敌人死亡后从房间存活计数中移除。

### 5.6 数据驱动

使用 C# 定义自定义 `Resource` 类：

- `WeaponDefinition`
- `EnemyDefinition`
- `UpgradeDefinition`
- `RoomDefinition`

原则：

- 定义类使用 `public partial class ... : Resource`，需要在编辑器中直接创建的类型添加 `[GlobalClass]`。
- 可编辑字段或属性使用 `[Export]`，不依赖 GDScript 动态字典模拟类型。
- 内容数值存放在 `.tres` 数据文件，不散落在场景脚本。
- Resource 只保存定义；当前生命、冷却等运行时状态不得写回共享 Resource。
- 每个定义必须有稳定字符串 ID。
- 引用缺失或重复 ID 时，开发构建立即报错。

### 5.7 房间和局内生成

每个房间场景必须遵循：

```text
RoomRoot (Node3D)
├── Geometry
├── Collision
├── NavigationRegion3D
├── Connectors
│   ├── North (Marker3D)
│   ├── East (Marker3D)
│   ├── South (Marker3D)
│   └── West (Marker3D)
├── EnemySpawnPoints
├── RewardSpawnPoints
├── PlayerSpawnPoint
└── RoomController
```

生成规则：

- 使用带 seed 的 `RandomNumberGenerator`。
- 同一 seed 必须产生相同的房间序列和连接关系。
- 首房间为入口，末房间为 Boss。
- 普通房间之间可插入奖励或精英房。
- 连接前验证接口方向、尺寸和占用状态。
- 房间清理后才打开出口。
- 生成失败时最多重试固定次数；超过次数回退到预定义安全布局，不得无限循环。

首版允许一次只激活当前房间及相邻房间，减少导航和渲染开销。

### 5.8 运行状态和保存

- `RunManager` 保存本局 seed、房间索引、玩家局内属性、升级和当前状态。
- 本局死亡后销毁所有局内状态并创建新 run。
- `SaveManager` 只保存设置和未来的局外进度。
- 第一版不支持中途保存或恢复一局。
- 保存文件损坏时使用默认设置启动，并输出明确警告，不让游戏崩溃。

## 6. 分阶段实施

Codex CLI 每次只执行一个阶段。上一阶段全部通过后，才能进入下一阶段。

### Phase 0：项目启动和可重复验证

目标：得到可启动、可测试、可由 Codex CLI 持续修改的空项目。

任务：

1. 初始化 Git 仓库并创建 `.gitignore`。
2. 验证 `dotnet --version`，并确认 `godot` 指向 Godot .NET 版本。
3. 创建 Godot C# 3D 项目和上述目录结构。
4. 让 Godot 生成并提交 `.sln` 与 `.csproj`；不得手写不匹配引擎版本的 `Godot.NET.Sdk` 版本号。
5. 在 `.csproj` 启用 nullable reference types 和 NuGet lock file。
6. 创建 `AGENTS.md`，记录命令、架构约束和验证要求。
7. 创建主场景和灰色空房间。
8. 配置基础渲染、1280×720 拉伸策略和物理层名称。
9. 创建 `tests/RunAll.cs` 和 `tests/TestRunner.tscn` 自包含测试入口。
10. 在 `README.md` 写明启动、构建、测试和目录说明。

验证命令：

```bash
dotnet --version
dotnet restore
dotnet build --no-restore
godot --headless --path . --build-solutions --quit
godot --headless --path . res://tests/TestRunner.tscn
```

验收标准：

1. 五条命令都以退出码 0 结束。
2. `.sln`、`.csproj` 和 NuGet lock file 已生成并纳入版本控制。
3. C# 编译警告为零。
4. Godot 不输出程序集构建失败、资源缺失或无效节点路径。
5. 主场景可以在 Godot .NET 编辑器中启动。
6. 项目只包含有意创建的源文件，不提交 `.godot/` 或 `.godot/mono/` 导入缓存。

### Phase 1：摄像机、输入和玩家移动

目标：键鼠和手柄都能稳定控制同一玩家。

任务：

1. 配置完整 InputMap。
2. 实现 `InputDeviceManager`。
3. 创建正交 `CameraRig3D`。
4. 创建 `CharacterBody3D` 玩家灰盒。
5. 实现相对于摄像机的 XZ 移动。
6. 实现鼠标平面求交瞄准。
7. 实现右摇杆瞄准和最后方向保留。
8. 创建屏幕上的设备类型与瞄准方向调试显示。

验收标准：

1. WASD 和左摇杆均可完成八方向移动。
2. 斜向移动速度不高于轴向移动速度 1%。
3. 鼠标和右摇杆均能控制角色朝向。
4. 摇杆低于 `0.22` 死区时不触发设备切换。
5. 键鼠与手柄来回切换不需要暂停或重新载入场景。
6. 鼠标准星经过敌人高度或墙体时，地面瞄准点不跳变。
7. 单元测试覆盖输入向量归一化和摄像机相对方向转换。

### Phase 2：战斗垂直切片

目标：形成可操作、可受伤、可杀敌的基础战斗。

任务：

1. 实现玩家状态机。
2. 实现 `HealthComponent`、`Hitbox3D`、`Hurtbox3D` 和 `DamageInfo`。
3. 实现一种基础武器。
4. 实现翻滚、冷却和无敌窗口。
5. 实现基础敌人状态机和攻击。
6. 加入生命 HUD、受伤闪烁、命中停顿或轻量镜头反馈。
7. 实现暂停。

验收标准：

1. 玩家可以用键鼠或手柄攻击并击杀敌人。
2. 同一攻击对同一目标只结算一次。
3. 翻滚无敌窗口内不扣血，窗口外正常扣血。
4. 敌人攻击具有可观察的前摇和后摇。
5. 玩家死亡后停止输入和攻击，并显示重新开始入口。
6. 暂停后角色、敌人、弹体和冷却均停止推进。
7. 单元测试覆盖生命边界、重复命中、阵营过滤和无敌状态。
8. 集成测试覆盖玩家攻击敌人直至死亡的完整流程。

### Phase 3：3D 导航和房间生命周期

目标：敌人可在真实房间中追踪玩家，房间可被清理。

任务：

1. 创建带 NavMesh 的战斗房间模板。
2. 接入 `NavigationAgent3D`。
3. 实现路径更新节流和近距离直接追踪。
4. 实现房间进入、封门、生成敌人、清理、开门流程。
5. 创建入口、战斗和奖励房间各一个。

验收标准：

1. 敌人能够绕过静态障碍接近玩家。
2. 房间载入首帧不会因导航尚未同步而获得空路径并永久停住。
3. 玩家进入未清理房间后出口关闭。
4. 最后一个敌人死亡后出口打开且只触发一次。
5. 玩家不能通过关闭的门离开房间。
6. 连续重开房间 20 次不产生重复信号连接或残留敌人。

### Phase 4：程序化 Run

目标：从入口到 Boss 的房间序列可按 seed 生成和重玩。

任务：

1. 实现房间连接器和占用验证。
2. 实现带 seed 的房间图生成器。
3. 实现安全布局回退。
4. 实现 `RunManager` 和房间推进。
5. 实现死亡后重新生成新 run。
6. 添加调试面板显示 seed、当前房间和生成图。

验收标准：

1. 相同 seed 连续运行 10 次得到相同房间序列。
2. 不同 seed 能产生至少 3 种可观察布局。
3. 每个生成布局都存在入口到 Boss 的可达路径。
4. 任何房间不得与非目标房间几何重叠。
5. 生成器无法满足约束时，在固定重试次数内使用安全布局。
6. 死亡重开后旧房间、旧敌人和旧信号不再存在。
7. 使用 100 个自动 seed 运行生成测试，无崩溃、无限循环或不可达 Boss。

### Phase 5：武器、升级和奖励循环

目标：让一局游戏产生可感知的成长与构筑差异。

任务：

1. 实现 `WeaponDefinition` 和两种额外武器。
2. 实现经验、等级和升级三选一。
3. 实现 `UpgradeDefinition` 以及至少 12 个升级。
4. 实现奖励房和战利品掉落。
5. 支持可重复升级、互斥升级和最大等级。
6. 暂停游戏并完整支持手柄导航升级 UI。

验收标准：

1. 玩家升级时游戏暂停，出现三个不同的合法选项。
2. 键鼠和手柄都能选择升级。
3. 选择后效果立即生效，UI 关闭，游戏恢复。
4. 已达最大等级的升级不再进入候选池。
5. 候选不足三个时有确定性的降级策略，不出现空卡片。
6. 三种武器在攻击范围、节奏或风险上有明显差异。
7. 数据定义中出现重复 ID 时，测试失败并指出冲突 ID。

### Phase 6：敌人阵容和 Boss

目标：完成 10 至 15 分钟的基础战斗节奏。

任务：

1. 扩展到 5 种普通敌人。
2. 添加精英修饰或独立精英敌人。
3. 创建 Boss 房和 Boss 状态机。
4. 实现 Boss 阶段切换、攻击提示和胜利流程。
5. 调整房间敌人预算和难度曲线。

验收标准：

1. 五种普通敌人至少覆盖追击、远程、冲锋、范围控制和支援中的五种不同职责。
2. 所有不可避免伤害都必须有至少一种可执行的规避方式。
3. Boss 至少拥有三种攻击模式，且不会永久卡在状态之间。
4. Boss 死亡只触发一次胜利流程。
5. 自动状态测试运行 Boss 状态机 10 分钟，无死循环或非法状态。
6. 一次正常完整 run 的目标时间为 10 至 15 分钟；若偏差超过 20%，记录原因并调整。

### Phase 7：正式 3D 资产管线

目标：在不破坏玩法节点和碰撞的情况下替换灰盒。

任务：

1. 定义 Blender 单位、轴向、命名、骨骼和动画命名规范。
2. 制作一个角色模型和一个敌人模型。
3. 导出 `.glb` 并导入 Godot。
4. 使用继承场景或 VisualRoot 包装导入资源，避免直接修改导入场景。
5. 配置 `AnimationTree`，接入移动、攻击、翻滚、受伤和死亡动画。
6. 验证材质、背面剔除、阴影和动画事件。

验收标准：

1. 重新导出 `.glb` 后，Godot 自定义脚本、碰撞和游戏节点不丢失。
2. 模型比例、原点、朝向和武器挂点符合规范。
3. 动画状态与玩法状态同步，不依赖动画帧率计算伤害。
4. 攻击伤害窗口由显式事件或状态计时控制，可在无模型的 headless 测试中验证。
5. 灰盒与正式模型可通过替换 `VisualRoot` 切换，不修改玩家或敌人主逻辑。

### Phase 8：设置、性能和发布候选

目标：形成可分发的 MVP 构建。

任务：

1. 完成设置保存和损坏回退。
2. 完成音量、震动、摇杆灵敏度、窗口和分辨率设置。
3. 检查键鼠与手柄 UI 导航。
4. 增加对象池或其他经过测量后确有必要的优化。
5. 配置 macOS 和 Windows 导出预设。
6. 运行完整回归测试和 30 分钟 soak test。

验收标准：

1. 设置在重启后保留。
2. 损坏的设置文件不会阻止游戏启动。
3. 手柄断开后自动回退到键鼠，并显示正确 UI。
4. 战斗房间的目标性能为 60 FPS；测试硬件未确定时，先记录 GPU、CPU、分辨率和最坏帧时间，不虚构结论。
5. 30 分钟自动运行不出现持续增长的节点数、信号连接、孤儿对象或错误日志。
6. macOS 和 Windows 导出均可进入主菜单、开始一局、完成战斗、死亡并重开。

## 7. 测试策略

| 层级 | 内容 | 执行方式 |
|---|---|---|
| C# 编译 | nullable、Godot analyzers、类型和 API 使用 | `dotnet build --no-restore` |
| Godot 构建检查 | C# solution、资源路径和场景加载 | `godot --headless --path . --build-solutions --quit` |
| 单元测试 | 纯 C# 逻辑、Resource 校验、伤害、输入转换、生成算法 | `tests/RunAll.cs` |
| 集成测试 | 玩家攻击、房间清理、升级选择、死亡重开 | 独立测试场景 |
| 生成测试 | 100 个 seed 的可达性、重叠和终止性 | headless 批量运行 |
| Soak test | 重复生成、战斗和重开，观察泄漏与错误 | 30 分钟 headless 或可视运行 |
| 人工 QA | 操作手感、输入切换、攻击可读性、Boss 公平性 | 键鼠和至少一种手柄 |

测试规则：

- 每个 bug 修复先添加能复现问题的测试或最小验证场景。
- 测试不得依赖随机默认 seed；必须显式设置 seed。
- headless 测试不得依赖渲染结果。
- 纯算法尽量写成不依赖 SceneTree 的 C# 类，以便快速测试。
- `RunAll.cs` 负责累计失败并通过 `GetTree().Quit(exitCode)` 返回非零退出码，不能只打印错误后正常退出。
- 动画和视觉验收必须另有人工 QA 清单。
- 每阶段完成时保存命令输出摘要，错误和警告必须解释或消除。

## 8. `AGENTS.md` 必须包含的内容

Codex CLI 在 Phase 0 创建 `AGENTS.md`，至少写入：

1. 项目使用 Godot 4.7.1 .NET 版本、C# 和至少 .NET 8。
2. 所有玩法使用 3D 节点和 3D 物理，不混用 2D 物理。
3. 玩家和敌人只在 XZ 平面移动。
4. 业务逻辑不得直接判断具体键位。
5. 导入的 `.glb` 场景不得直接修改，使用继承场景或包装节点。
6. 共享 Resource 不得保存运行时可变状态。
7. C# 类型使用 `partial`，类名与文件名一致，并遵守 Godot C# `PascalCase` API。
8. 每次修改后必须运行 `dotnet build --no-restore`、Godot solution 构建检查和相关测试。
9. 不得在测试失败或编译存在警告时继续下一阶段。
10. 不得擅自增加插件、第三方 NuGet 包、联网依赖或 MCP。
11. 必须提交 `.sln`、`.csproj` 和 NuGet lock file。
12. 不得提交 `.godot/`、`.godot/mono/`、导出构建、临时缓存或用户设置。

## 9. Codex CLI 工作方式

### 9.1 首次启动提示词

将本文件复制到新项目根目录，命名为 `IMPLEMENTATION_PLAN.md`，然后在该目录启动 Codex CLI，发送：

```text
阅读 IMPLEMENTATION_PLAN.md。

这是一个绿地 Godot 4.7.1 C# 项目。只执行 Phase 0，不要提前实现后续阶段。

要求：
1. 开始前检查当前目录、Godot .NET 版本和 dotnet SDK。
2. 创建 AGENTS.md，并把计划中的工程约束写进去。
3. 全部玩法代码使用 C#；类名与文件名一致，使用 partial class 和 Godot C# PascalCase API。
4. 由 Godot .NET 创建匹配引擎版本的 solution 和 project，不猜测 Godot.NET.Sdk 版本。
5. 完成后运行 Phase 0 的全部验证命令。
6. 如果验证失败，修复后重新运行；不要通过忽略错误或警告完成任务。
7. 最后报告创建的文件、验证结果、遗留风险以及下一阶段的启动条件。
```

### 9.2 后续阶段提示词

```text
阅读 AGENTS.md 和 IMPLEMENTATION_PLAN.md。

执行 Phase N，且只执行 Phase N。

开始前：
- 检查上一阶段的验收标准是否仍然通过。
- 检查现有实现，不要重复创建已有系统。

执行中：
- 遵守计划中的架构边界。
- 添加本阶段要求的测试。
- 不引入计划外插件或联网依赖。

结束前：
- 运行静态检查、完整单元测试和本阶段集成测试。
- 逐条对照本阶段验收标准。
- 更新 README 中已实现功能和运行方式。

最后输出：
1. 完成项。
2. 未完成项。
3. 运行过的验证命令及结果。
4. 改动文件列表。
5. 是否满足进入下一阶段的条件。
```

### 9.3 Codex CLI 停止条件

出现以下情况时应停止并报告，不得自行扩大范围：

- Godot 版本与计划不兼容。
- 未安装 Godot .NET 版本或最低要求的 .NET SDK。
- `Godot.NET.Sdk` restore 失败或配置的 SDK 与引擎版本不匹配。
- 除首次官方 NuGet restore 外，需要安装第三方插件、第三方 NuGet 包或访问其他网络服务。
- 需要改变已经锁定的输入、坐标系或房间生成方案。
- 上一阶段测试无法通过。
- 导入资产缺少源文件、骨骼、贴图或动画约定。
- 验收标准之间发生冲突。
- 需要删除或覆盖用户已有资源。

## 10. 每阶段交付格式

Codex CLI 每阶段结束时使用以下格式：

```text
STATUS: DONE | DONE_WITH_CONCERNS | BLOCKED

PHASE:

CHANGED:
- ...

VERIFICATION:
- command: ...
  result: PASS | FAIL

ACCEPTANCE:
- [x] ...
- [ ] ...

CONCERNS:
- ...

NEXT:
- 可以进入 Phase N+1 / 不能进入，原因是 ...
```

## 11. 回滚和版本控制

- 每个 Phase 使用独立分支或至少一个独立提交。
- 进入下一 Phase 前建立可运行的 Git 标签，例如 `phase-1-complete`。
- 不使用 `git reset --hard` 或覆盖用户文件作为修复手段。
- 场景或数据格式改变时，先提供迁移脚本或兼容读取，再删除旧格式。
- Phase 0 至 Phase 6 的主要回滚方式是回退当前 Phase 的提交。
- 正式模型导入失败时，保留灰盒 VisualRoot，游戏必须仍可运行。
- 保存文件格式改变时增加版本号和迁移路径；无法迁移则备份旧文件并回到默认设置。

## 12. MVP Definition of Done

只有全部满足时才称为 MVP：

1. 玩家可以用键鼠完成一局。
2. 玩家可以只用手柄完成同一局，包括菜单、升级和重新开始。
3. 游戏过程中可以无缝切换输入设备。
4. 一局包含入口、6 至 10 个有效房间和 Boss。
5. 三种武器、五种普通敌人、十二个升级和一个 Boss 均可实际出现。
6. 相同 seed 生成相同房间图。
7. 100 个自动 seed 均可到达 Boss。
8. 玩家死亡后可以重新开始，且无旧状态泄漏。
9. macOS 和 Windows 导出均完成启动到重开的一次烟雾测试。
10. 静态检查、单元测试、集成测试和生成测试全部通过。
11. 已记录性能测试环境，目标战斗场景维持 60 FPS。
12. 错误日志中不存在未解释的持续错误、资源缺失或脚本异常。

## 13. 当前未知项

这些未知项不阻碍 Phase 0 至 Phase 2，但必须在对应阶段前确认：

| 未知项 | 最晚确认时间 | 默认处理 |
|---|---|---|
| 近战还是远程作为第一把武器 | Phase 2 前 | 先做方向性近战攻击 |
| 最终美术风格 | Phase 7 前 | 低多边形卡通灰盒 |
| 是否需要自动锁定最近敌人 | Phase 2 前 | 不自动锁定，只保留瞄准方向 |
| 翻滚是否穿过敌人 | Phase 2 前 | 可穿过敌人，不穿墙 |
| 局外成长 | MVP 之后 | 不实现 |
| 目标测试硬件 | Phase 8 前 | 测量并记录当前开发机 |
| PlayStation 图标授权与最终素材 | 发布前 | 开发阶段使用文字或通用图标 |

## 14. 官方技术参考

- Godot C# 基础与前置条件：https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_basics.html
- Godot C# 与 GDScript API 差异：https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/c_sharp_differences.html
- Godot C# 编译诊断：https://docs.godotengine.org/en/stable/tutorials/scripting/c_sharp/diagnostics/index.html
- Godot `CharacterBody3D`：https://docs.godotengine.org/en/stable/classes/class_characterbody3d.html
- Godot `InputMap`：https://docs.godotengine.org/en/stable/classes/class_inputmap.html
- Godot 3D Navigation 概览：https://docs.godotengine.org/en/stable/tutorials/navigation/navigation_introduction_3d.html
- Godot Navigation Maps：https://docs.godotengine.org/en/stable/tutorials/navigation/navigation_using_navigationmaps.html
- Godot 3D 场景导入：https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/importing_3d_scenes/index.html
- Godot 推荐 glTF 2.0 / `.glb`：https://docs.godotengine.org/en/stable/tutorials/assets_pipeline/importing_3d_scenes/available_formats.html
