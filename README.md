# Ground Drop Stack & Pickup / 掉落物合并与拾取

Merge world-item stacks and reserve pickups; commit the quantity actually accepted by inventory.

处理地面堆叠合并、拾取期间预留和部分拾取数量一致性。

**Unity target:** 2022.3 LTS / Unity 6 · **C#** · **MIT**

## Quick start / 快速开始

1. In Unity, open Window → Package Manager → + → Install package from git URL. Paste:

   `https://github.com/sdssdsdsddss/unity-ground-drop-pickup.git#v0.1.0`

   或下载 Release ZIP 后解压，选择 Add package from disk，选择根目录的 package.json。
2. Select the package → Samples → Import **Quick Start**. 选择包，导入 Quick Start 示例。
3. Attach to an empty GameObject. Expected: Accepted: 3; remaining in target pile: 7. The other pile retains 3.

挂在空物体运行。应打印 Accepted: 3; remaining in target pile: 7。另一堆保留 3。

完整示例脚本：

```csharp
using UnityEngine;
using Reusable.GroundDrops;
public class GroundDropPickupExample : MonoBehaviour
{
    void Start()
    {
        var world = new DropRegistry();
        long a = world.Spawn("wood",8,10,0,0,0);
        world.Spawn("wood",5,10,.2,0,0);
        world.MergeNearby(0,1,8);
        if (world.TryReserve(a,5,1,out var ticket))
        {
            int capacityLeft = 3;
            world.TryCommit(ticket,(key,offered)=>Mathf.Min(capacityLeft,offered),2,0,out int accepted);
            world.TryGet(a,out var pile);
            Debug.Log($"Accepted: {accepted}; remaining in target pile: {pile.Count}");
        }
    }
}
```

[API 使用手册（中文）](Documentation~/API.zh-CN.md) · [版本记录](CHANGELOG.md) · [MIT License](LICENSE)

> Validation status: standalone C# core tests passed; Unity Editor, rendering and sample Play mode have not yet been run. 以下为预期效果，不是 Unity 实机验证结果。

Unity 地面掉落物的数量合并与拾取一致性核心：按空间网格筛选相邻同种物品、优先填充大堆叠、限制单次合并工作量、在拾取动画期间预留对象，并按照背包实际接收数量扣减地面堆叠。没有绑定具体游戏背包、DOTween 或 Sprite；表现层通过快照同步。

## 安装
解压并从 Unity Package Manager → + → Add package from disk 选择 package.json。适用于 Unity 2022.3 / Unity 6 的 .NET Standard 2.1。无其他包依赖。

## 快速接入
    using Reusable.GroundDrops;
    var world = new DropRegistry();
    long drop1 = world.Spawn("wood", 8, 10, 0, 0, 0);
    long drop2 = world.Spawn("wood", 5, 10, .2, 0, 0);
    world.MergeNearby(now: 0, radius: 1, budget: 8, postMergeDelay: .2);
    // drop1 = 10, drop2 = 3。物品总数仍为 13。
    // 播放拾取动画前尝试保留目标：
    if (world.TryReserve(drop1, 5, .25, out var ticket))
    {
        // 动画完成时（示例中背包只收了 3 个）：
        world.TryCommit(ticket, (key, offered) => 3,
            now: .5, returnDelay: .2, out int accepted);
        // 动画中断则改调用 world.Cancel(ticket, now)。
    }
    var snapshots = new System.Collections.Generic.List<DropSnapshot>();
    world.CopySnapshots(snapshots);

## 使用契约
- 在 Unity 主线程使用一个 registry 对应一个地面区域。用游戏时间驱动 now（始终选择同一时间源并保持非递减）；MergeNearby 在一段时间一次的更新中调用，不必每帧。位置使用双精度 2D 坐标；3D 地面可使用 x/z。
- Spawn 一次创建一个合法堆叠，count 不超过 capacity。相同物品 key 必须代表真实可堆叠等价性；不同耐久、品质、绑定属主等需要不同 key。不同 capacity 不合并。
- 空间网格仅检查本格和邻格，复用内部列表；预算限制成功合并次数，不代表固定时间上限。稠密格最坏仍可能平方级；大堆吸小堆、相等时小 ID 吸大 ID，避免同一批无效反向搬运。
- Ticket 代表本次独占拾取预留，不会预先扣掉地面数量。接收函数必须原子执行并返回实际接收数（0..offered），不能部分修改后抛出异常，也不能在回调内修改 registry。失败抛异常时保留预留以便调用者处理；动画失败/invalidate 时显式 Cancel。外部背包事务的安全是调用者契约，非本模块能替它保证。
- 快照用于创建/更新/销毁对应 GameObject。MergeNearby 不移动物体、没有固定动画；允许外部表现层监听新旧快照或实现吸收动画。Expire 只移除未预留且足够久未交互的记录。
- 已提供纯逻辑 API 和测试；不是一整套背包 UI、自动拾取检测或现成视觉预制体。

## 验证
.NET 8 C# 9 独立测试 13 组通过，包括部分合并、1000 堆压力下数量守恒、近邻与距离平局、异对象/重复票据、背包只接收部分、回调异常、拾取锁、过期、重入和无效结果。netstandard2.1 编译零错误。附 Unity EditMode 测试但未运行 Unity Editor。独立测试：dotnet run --project Tests~/Standalone/Standalone.csproj -c Release。

## License

MIT. See [LICENSE](LICENSE).

## Run Unity EditMode tests / Unity 测试

在目标 Unity 工程的 Packages/manifest.json 的根级别加入或扩展 `"testables": ["com.sdasd.ground-drops"]`，然后打开 Window → General → Test Runner，切换 EditMode 并运行对应测试。需要安装 Unity Test Framework。
