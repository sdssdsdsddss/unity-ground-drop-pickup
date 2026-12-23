using NUnit.Framework;
using Reusable.GroundDrops;
namespace Reusable.GroundDrops.Tests
{
    public class DropRegistryTests
    {
        [Test] public void PartialMergeKeepsTotal()
        {
            var r=new DropRegistry();
            var a=r.Spawn("wood",8,10,0,0,0);
            var b=r.Spawn("wood",5,10,.2,0,0);
            Assert.That(r.MergeNearby(0,1,5),Is.EqualTo(1));
            Assert.That(r.TryGet(a,out var first),Is.True);
            Assert.That(r.TryGet(b,out var second),Is.True);
            Assert.That(first.Count,Is.EqualTo(10));
            Assert.That(second.Count,Is.EqualTo(3));
        }
        [Test] public void PartialPickupAndDuplicateCommit()
        {
            var r=new DropRegistry();var id=r.Spawn("wood",5,10,0,0,0);
            Assert.That(r.TryReserve(id,5,0,out var t),Is.True);
            Assert.That(r.TryReserve(id,5,0,out _),Is.False);
            Assert.That(r.TryCommit(t,(key,n)=>2,1,0,out var accepted),Is.True);
            Assert.That(accepted,Is.EqualTo(2));
            Assert.That(r.TryGet(id,out var drop),Is.True);
            Assert.That(drop.Count,Is.EqualTo(3));
            Assert.That(r.TryCommit(t,(key,n)=>n,1,0,out _),Is.False);
        }
    }
}
