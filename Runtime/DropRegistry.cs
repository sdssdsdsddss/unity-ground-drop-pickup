using System;
using System.Collections.Generic;

namespace Reusable.GroundDrops
{
    /// <summary>只读地面堆叠快照，用于同步表现层。</summary>
    /// <remarks>Immutable view. Inventory identity is a caller-defined stable item key.</remarks>
    public readonly struct DropSnapshot
    {
        /// <summary>掉落物唯一 ID。</summary>
        public readonly long Id;
        /// <summary>物品等价标识。</summary>
        public readonly string ItemKey;
        /// <summary>数量。</summary>
        public readonly int Count;
        /// <summary>单堆上限。</summary>
        public readonly int Capacity;
        /// <summary>X 分量或中心坐标。</summary>
        public readonly double X;
        /// <summary>Y 分量或中心坐标。</summary>
        public readonly double Y;
        /// <summary>可交互时间。</summary>
        public readonly double ReadyAt;
        /// <summary>最近交互时间。</summary>
        public readonly double LastTouched;
        /// <summary>是否独占预留。</summary>
        public readonly bool Reserved;
        internal DropSnapshot(long id,string key,int count,int capacity,double x,double y,double ready,double touched,bool reserved)
        { Id=id;ItemKey=key;Count=count;Capacity=capacity;X=x;Y=y;ReadyAt=ready;LastTouched=touched;Reserved=reserved; }
    }

    /// <summary>一次独占拾取的票据，不会提前扣数量。</summary>
    public readonly struct PickupTicket
    {
        /// <summary>目标掉落物 ID。</summary>
        public readonly long DropId;
        /// <summary>预留允许接收的数量。</summary>
        public readonly int OfferedCount;
        internal readonly long Nonce;
        internal readonly DropRegistry Owner;
        internal PickupTicket(DropRegistry owner,long id,int offered,long nonce)
        { Owner=owner;DropId=id;OfferedCount=offered;Nonce=nonce; }
    }

    /// <summary>单地面区域的掉落记录、合并和拾取事务；在主线程使用。</summary>
    /// <remarks>Main-thread world-drop records. Spatially bucketed merging, pickup reservations, and committed quantity accounting are independent of scene/UI animation.</remarks>
    public sealed class DropRegistry
    {
        private sealed class Entry
        {
            internal long Id, Reservation;
            internal string ItemKey;
            internal int Count, Capacity, Offered;
            internal double X, Y, ReadyAt, LastTouched;
            internal DropSnapshot Snapshot => new DropSnapshot(Id,ItemKey,Count,Capacity,X,Y,ReadyAt,LastTouched,Reservation!=0);
        }
        private readonly struct Cell : IEquatable<Cell>
        {
            internal readonly int X,Y;
            internal Cell(int x,int y){X=x;Y=y;}
            public bool Equals(Cell other)=>X==other.X&&Y==other.Y;
            public override bool Equals(object obj)=>obj is Cell other&&Equals(other);
            public override int GetHashCode()=>unchecked(X*397^Y);
        }

        private readonly Dictionary<long,Entry> drops = new Dictionary<long,Entry>();
        private readonly Dictionary<Cell,List<Entry>> grid = new Dictionary<Cell,List<Entry>>();
        private readonly Stack<List<Entry>> reusableBuckets = new Stack<List<Entry>>();
        private readonly List<Entry> working = new List<Entry>();
        private long nextId, nextTicket;
        private bool insideSink;
        /// <summary>当前地面堆叠记录数。</summary>
        public int DropCount=>drops.Count;

        private void CheckMutation()
        { if(insideSink) throw new InvalidOperationException("Mutation during inventory commit is forbidden."); }
        private static bool Finite(double x)=>!double.IsNaN(x)&&!double.IsInfinity(x);
        private static void CheckTime(double t)
        { if(!Finite(t)) throw new ArgumentOutOfRangeException(nameof(t)); }
        private static double Delay(double t,double seconds)
        { CheckTime(t); if(!Finite(seconds)||seconds<0||!Finite(t+seconds))throw new ArgumentOutOfRangeException(nameof(seconds));return t+seconds; }

        /// <summary>新建一个合法堆叠。</summary>
        /// <param name="key">真实可堆叠等价的物品标识。</param>
        /// <param name="count">初始数量，正数且不超过 capacity。</param>
        /// <param name="capacity">单堆上限。</param>
        /// <param name="x">平面 X 坐标。</param>
        /// <param name="y">平面 Y 坐标。</param>
        /// <param name="now">一致的游戏时间（秒）。</param>
        /// <param name="pickupDelay">可拾取前等待秒数。</param>
        /// <returns>新掉落物 ID。</returns>
        public long Spawn(string key,int count,int capacity,double x,double y,double now,double pickupDelay=0)
        {
            CheckMutation();
            if(string.IsNullOrEmpty(key)) throw new ArgumentException("Item key required.",nameof(key));
            if(capacity<=0||count<=0||count>capacity)throw new ArgumentOutOfRangeException(nameof(count));
            if(!Finite(x)||!Finite(y))throw new ArgumentOutOfRangeException(nameof(x));
            double ready=Delay(now,pickupDelay);
            long id=checked(++nextId);
            drops.Add(id,new Entry{Id=id,ItemKey=key,Count=count,Capacity=capacity,X=x,Y=y,ReadyAt=ready,LastTouched=now});
            return id;
        }
        /// <summary>查询指定地面堆叠。</summary>
        /// <param name="id">掉落物 ID。</param>
        /// <param name="snapshot">存在时输出快照。</param>
        /// <returns>找到则 true。</returns>
        public bool TryGet(long id,out DropSnapshot snapshot)
        {
            if(drops.TryGetValue(id,out var entry)){snapshot=entry.Snapshot;return true;}
            snapshot=default;return false;
        }
        /// <summary>清空并按 ID 升序填充快照列表。</summary>
        /// <param name="destination">调用方持有的可复用列表。</param>
        /// <remarks>Replaces caller's list with current records in ascending ID order.</remarks>
        public void CopySnapshots(List<DropSnapshot> destination)
        {
            if(destination==null)throw new ArgumentNullException(nameof(destination));
            destination.Clear();foreach(var d in drops.Values)destination.Add(d.Snapshot);
            destination.Sort((a,b)=>a.Id.CompareTo(b.Id));
        }
        /// <summary>移动未预留的掉落物。</summary>
        /// <param name="id">掉落 ID。</param>
        /// <param name="x">新 X。</param>
        /// <param name="y">新 Y。</param>
        /// <param name="now">游戏时间。</param>
        /// <returns>移动成功为 true；不存在或被预留为 false。</returns>
        public bool Move(long id,double x,double y,double now)
        {
            CheckMutation();CheckTime(now);
            if(!Finite(x)||!Finite(y))throw new ArgumentOutOfRangeException(nameof(x));
            if(!drops.TryGetValue(id,out var e)||e.Reservation!=0)return false;
            e.X=x;e.Y=y;e.LastTouched=now;return true;
        }

        /// <summary>在动画开始前独占预留目标；数量不变。</summary>
        /// <param name="id">掉落物 ID。</param>
        /// <param name="wanted">希望拾取数量，正数。</param>
        /// <param name="now">游戏时间。</param>
        /// <param name="ticket">成功时输出本次票据。</param>
        /// <returns>成功为 true；目标不存在、已预留或尚未就绪为 false。</returns>
        /// <remarks>Reserve the drop exclusively while an animation/interaction runs. No quantities change yet.</remarks>
        public bool TryReserve(long id,int wanted,double now,out PickupTicket ticket)
        {
            CheckMutation();CheckTime(now);
            ticket=default;
            if(wanted<=0)throw new ArgumentOutOfRangeException(nameof(wanted));
            if(!drops.TryGetValue(id,out var e)||e.Reservation!=0||now<e.ReadyAt)return false;
            long nonce=checked(++nextTicket);int offered=Math.Min(wanted,e.Count);
            e.Reservation=nonce;e.Offered=offered;e.LastTouched=now;
            ticket=new PickupTicket(this,id,offered,nonce);return true;
        }
        private bool Resolve(PickupTicket ticket,out Entry e)
        {
            if(ReferenceEquals(ticket.Owner,this)&&drops.TryGetValue(ticket.DropId,out e)&&
               ticket.Nonce!=0&&ticket.Nonce==e.Reservation&&ticket.OfferedCount==e.Offered)return true;
            e=null;return false;
        }

        /// <summary>同步提交实际接收数量；重复或陈旧票据不会执行回调。回调异常时保留预留。</summary>
        /// <param name="ticket">本 registry 发出的有效票据。</param>
        /// <param name="accept">同步接收回调，返回 0 至 offered；不可重入或部分修改后抛异常。</param>
        /// <param name="now">游戏时间。</param>
        /// <param name="returnDelay">剩余堆叠的重试延迟。</param>
        /// <param name="accepted">实际接收数量。</param>
        /// <returns>票据有效且处理成功为 true。</returns>
        /// <remarks>Sink must synchronously accept between 0 and offered units, return the actual accepted count, not mutate this registry, and not partially mutate then throw. Invalid/stale tickets never invoke the sink. A sink exception retains reservation.</remarks>
        public bool TryCommit(PickupTicket ticket,Func<string,int,int> accept,double now,double returnDelay,out int accepted)
        {
            CheckMutation();
            if(accept==null)throw new ArgumentNullException(nameof(accept));
            accepted=0;double ready=Delay(now,returnDelay);
            if(!Resolve(ticket,out var e))return false;
            int amount;
            insideSink=true;
            try{amount=accept(e.ItemKey,e.Offered);}
            finally{insideSink=false;}
            if(amount<0||amount>e.Offered)throw new InvalidOperationException("Inventory returned an invalid accepted amount.");
            accepted=amount;e.Count-=amount;e.Reservation=0;e.Offered=0;e.LastTouched=now;
            if(e.Count==0)drops.Remove(e.Id);else e.ReadyAt=ready;
            return true;
        }

        /// <summary>取消当前预留，不扣数量。</summary>
        /// <param name="ticket">当前有效票据。</param>
        /// <param name="now">游戏时间。</param>
        /// <param name="retryDelay">再次可拾取前延迟。</param>
        /// <returns>取消成功为 true。</returns>
        /// <remarks>Call when a player/animation is disabled or pickup is aborted.</remarks>
        public bool Cancel(PickupTicket ticket,double now,double retryDelay=0)
        {
            CheckMutation();double ready=Delay(now,retryDelay);
            if(!Resolve(ticket,out var e))return false;
            e.Reservation=0;e.Offered=0;e.ReadyAt=ready;e.LastTouched=now;return true;
        }

        private static Cell CellFor(Entry e,double radius)
        {
            var x=Math.Floor(e.X/radius);var y=Math.Floor(e.Y/radius);
            // A one-cell margin permits ±1 neighbor lookups without integer overflow.
            if(!Finite(x)||!Finite(y)||x<int.MinValue+1d||x>int.MaxValue-1d||y<int.MinValue+1d||y>int.MaxValue-1d)
                throw new ArgumentOutOfRangeException(nameof(radius),"Drop position/radius exceeds the grid coordinate range.");
            return new Cell((int)x,(int)y);
        }
        private static bool Eligible(Entry e,double now)=>e.Count>0&&e.Reservation==0&&now>=e.ReadyAt;
        private static int TargetOrder(Entry a,Entry b){int c=b.Count.CompareTo(a.Count);return c!=0?c:a.Id.CompareTo(b.Id);}
        private void ClearGrid()
        { foreach(var bucket in grid.Values){bucket.Clear();reusableBuckets.Push(bucket);}grid.Clear();working.Clear(); }

        /// <summary>按距离与容量筛选同种堆叠，保持数量守恒，不改变位置。</summary>
        /// <param name="now">游戏时间。</param>
        /// <param name="radius">正合并半径。</param>
        /// <param name="budget">本次成功转移次数上限。</param>
        /// <param name="postMergeDelay">合并后的交互延迟。</param>
        /// <returns>实际成功合并次数。</returns>
        /// <remarks>Merges nearby same-key, same-capacity drops. Largest target first; nearest eligible source, then smallest ID for distance ties. Budget counts successful transfers. Call at a low frequency rather than every frame. Positions remain unchanged.</remarks>
        public int MergeNearby(double now,double radius,int budget,double postMergeDelay=0)
        {
            CheckMutation();double ready=Delay(now,postMergeDelay);
            if(!Finite(radius)||radius<=0||!Finite(radius*radius))throw new ArgumentOutOfRangeException(nameof(radius));
            if(budget<0)throw new ArgumentOutOfRangeException(nameof(budget));
            if(budget==0||drops.Count<2)return 0;
            ClearGrid();
            try
            {
                // Precompute all cells before mutating any drop. Buckets/lists are reused across ticks.
                foreach(var e in drops.Values)
                {
                    if(!Eligible(e,now))continue;
                    var c=CellFor(e,radius);
                    if(!grid.TryGetValue(c,out var bucket))
                    { bucket=reusableBuckets.Count>0?reusableBuckets.Pop():new List<Entry>();grid.Add(c,bucket); }
                    bucket.Add(e);working.Add(e);
                }
                working.Sort(TargetOrder);
                int merged=0;
                double radiusSq=radius*radius;
                foreach(var target in working)
                {
                    if(merged>=budget)break;
                    if(!Eligible(target,now)||target.Count>=target.Capacity)continue;
                    var c=CellFor(target,radius);Entry nearest=null;double best=double.PositiveInfinity;
                    for(int dy=-1;dy<=1;dy++)for(int dx=-1;dx<=1;dx++)
                    {
                        if(!grid.TryGetValue(new Cell(c.X+dx,c.Y+dy),out var bucket))continue;
                        foreach(var source in bucket)
                        {
                            if(ReferenceEquals(source,target)||!Eligible(source,now)||source.Capacity!=target.Capacity||
                               !StringComparer.Ordinal.Equals(source.ItemKey,target.ItemKey)||
                               source.Count>target.Count||(source.Count==target.Count&&source.Id<target.Id))continue;
                            double px=source.X-target.X,py=source.Y-target.Y,dist=px*px+py*py;
                            if(dist>radiusSq||dist>best||(dist==best&&nearest!=null&&source.Id>=nearest.Id))continue;
                            best=dist;nearest=source;
                        }
                    }
                    if(nearest==null)continue;
                    int added=Math.Min(target.Capacity-target.Count,nearest.Count);
                    target.Count+=added;nearest.Count-=added;
                    target.LastTouched=nearest.LastTouched=now;target.ReadyAt=nearest.ReadyAt=ready;
                    if(nearest.Count==0)drops.Remove(nearest.Id);
                    merged++;
                }
                return merged;
            }
            finally { ClearGrid(); }
        }

        /// <summary>删除达到闲置时长的未预留堆叠。</summary>
        /// <param name="now">游戏时间。</param>
        /// <param name="idleSeconds">闲置时长阈值，非负。</param>
        /// <returns>删除记录数量。</returns>
        /// <remarks>Removes unreserved records idle for at least idleSeconds; reserved records cannot expire.</remarks>
        public int Expire(double now,double idleSeconds)
        {
            CheckMutation();CheckTime(now);if(!Finite(idleSeconds)||idleSeconds<0)throw new ArgumentOutOfRangeException(nameof(idleSeconds));
            working.Clear();foreach(var e in drops.Values)if(e.Reservation==0&&now-e.LastTouched>=idleSeconds)working.Add(e);
            int n=working.Count;foreach(var e in working)drops.Remove(e.Id);working.Clear();return n;
        }
    }
}
