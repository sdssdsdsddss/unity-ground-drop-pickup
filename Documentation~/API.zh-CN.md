# 掉落物合并与拾取 · API 使用手册

处理地面堆叠合并、拾取期间预留和部分拾取数量一致性。
## 公共接口

### `Runtime/DropRegistry.cs`

`public readonly struct DropSnapshot`

只读地面堆叠快照，用于同步表现层。


`public readonly long Id;`

掉落物唯一 ID。


`public readonly string ItemKey;`

物品等价标识。


`public readonly int Count;`

数量。


`public readonly int Capacity;`

单堆上限。


`public readonly double X;`

X 分量或中心坐标。


`public readonly double Y;`

Y 分量或中心坐标。


`public readonly double ReadyAt;`

可交互时间。


`public readonly double LastTouched;`

最近交互时间。


`public readonly bool Reserved;`

是否独占预留。


`public readonly struct PickupTicket`

一次独占拾取的票据，不会提前扣数量。


`public readonly long DropId;`

目标掉落物 ID。


`public readonly int OfferedCount;`

预留允许接收的数量。


`public sealed class DropRegistry`

单地面区域的掉落记录、合并和拾取事务；在主线程使用。


`public int DropCount`

当前地面堆叠记录数。


`public long Spawn(string key,int count,int capacity,double x,double y,double now,double pickupDelay=0)`

新建一个合法堆叠。

- `key`：真实可堆叠等价的物品标识。
- `count`：初始数量，正数且不超过 capacity。
- `capacity`：单堆上限。
- `x`：平面 X 坐标。
- `y`：平面 Y 坐标。
- `now`：一致的游戏时间（秒）。
- `pickupDelay`：可拾取前等待秒数。
- 返回：新掉落物 ID。

`public bool TryGet(long id,out DropSnapshot snapshot)`

查询指定地面堆叠。

- `id`：掉落物 ID。
- `snapshot`：存在时输出快照。
- 返回：找到则 true。

`public void CopySnapshots(List<DropSnapshot> destination)`

清空并按 ID 升序填充快照列表。

- `destination`：调用方持有的可复用列表。

`public bool Move(long id,double x,double y,double now)`

移动未预留的掉落物。

- `id`：掉落 ID。
- `x`：新 X。
- `y`：新 Y。
- `now`：游戏时间。
- 返回：移动成功为 true；不存在或被预留为 false。

`public bool TryReserve(long id,int wanted,double now,out PickupTicket ticket)`

在动画开始前独占预留目标；数量不变。

- `id`：掉落物 ID。
- `wanted`：希望拾取数量，正数。
- `now`：游戏时间。
- `ticket`：成功时输出本次票据。
- 返回：成功为 true；目标不存在、已预留或尚未就绪为 false。

`public bool TryCommit(PickupTicket ticket,Func<string,int,int> accept,double now,double returnDelay,out int accepted)`

同步提交实际接收数量；重复或陈旧票据不会执行回调。回调异常时保留预留。

- `ticket`：本 registry 发出的有效票据。
- `accept`：同步接收回调，返回 0 至 offered；不可重入或部分修改后抛异常。
- `now`：游戏时间。
- `returnDelay`：剩余堆叠的重试延迟。
- `accepted`：实际接收数量。
- 返回：票据有效且处理成功为 true。

`public bool Cancel(PickupTicket ticket,double now,double retryDelay=0)`

取消当前预留，不扣数量。

- `ticket`：当前有效票据。
- `now`：游戏时间。
- `retryDelay`：再次可拾取前延迟。
- 返回：取消成功为 true。

`public int MergeNearby(double now,double radius,int budget,double postMergeDelay=0)`

按距离与容量筛选同种堆叠，保持数量守恒，不改变位置。

- `now`：游戏时间。
- `radius`：正合并半径。
- `budget`：本次成功转移次数上限。
- `postMergeDelay`：合并后的交互延迟。
- 返回：实际成功合并次数。

`public int Expire(double now,double idleSeconds)`

删除达到闲置时长的未预留堆叠。

- `now`：游戏时间。
- `idleSeconds`：闲置时长阈值，非负。
- 返回：删除记录数量。

## 快速集成与预期结果
挂在空物体运行。应打印 Accepted: 3; remaining in target pile: 7。另一堆保留 3。
## 生命周期与限制
详见主 README 的使用契约、参数单位及验证说明。所有示例预期值尚未在 Unity Editor 实机运行。
