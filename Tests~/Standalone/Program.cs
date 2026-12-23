using System;
using System.Collections.Generic;
using Reusable.GroundDrops;
class Program
{
 static int n;static void Check(bool ok,string msg){if(!ok)throw new Exception(msg);}
 static void Run(string name,Action a){a();n++;Console.WriteLine("PASS "+name);}
 static int Count(DropRegistry r,long id)=>r.TryGet(id,out var d)?d.Count:0;
 static int Sum(DropRegistry r){var a=new List<DropSnapshot>();r.CopySnapshots(a);int n=0;foreach(var d in a)n+=d.Count;return n;}
 static void Main()
 {
  Run("partial merge preserves counts",()=>{var r=new DropRegistry();long a=r.Spawn("ore",8,10,0,0,0),b=r.Spawn("ore",5,10,.1,0,0);Check(r.MergeNearby(0,1,10)==1,"merge");Check(Count(r,a)==10&&Count(r,b)==3,"partial");Check(Sum(r)==13,"conservation");});
  Run("same type merge removes empty source",()=>{var r=new DropRegistry();long a=r.Spawn("ore",5,10,0,0,0),b=r.Spawn("ore",2,10,.1,0,0);Check(r.MergeNearby(0,1,1)==1&&Count(r,a)==7&&Count(r,b)==0&&r.DropCount==1,"remove");});
  Run("different type capacity and range excluded",()=>{var r=new DropRegistry();long a=r.Spawn("ore",2,10,0,0,0);r.Spawn("wood",2,10,.1,0,0);r.Spawn("ore",3,20,.1,0,0);r.Spawn("ore",4,10,2,0,0);Check(r.MergeNearby(0,1,10)==0&&Count(r,a)==2,"filters");});
  Run("negative cell boundary",()=>{var r=new DropRegistry();r.Spawn("ore",2,10,-.1,0,0);r.Spawn("ore",2,10,.1,0,0);Check(r.MergeNearby(0,1,1)==1&&r.DropCount==1,"neighbor");});
  Run("nearest deterministic tie",()=>{var r=new DropRegistry();long a=r.Spawn("x",9,10,0,0,0),b=r.Spawn("x",2,10,-.5,0,0),c=r.Spawn("x",2,10,.5,0,0);r.MergeNearby(0,1,1);Check(Count(r,a)==10&&Count(r,b)==1&&Count(r,c)==2,"tie");});
  Run("exclusive reservation and duplicate commit",()=>{var r=new DropRegistry();long a=r.Spawn("x",5,10,0,0,0);Check(r.TryReserve(a,5,0,out var t),"reserve");Check(!r.TryReserve(a,5,0,out _),"duplicate");Check(r.TryCommit(t,(k,v)=>2,1,0,out var n)&&n==2&&Count(r,a)==3,"partial");Check(!r.TryCommit(t,(k,v)=>throw new Exception("stale"),1,0,out _),"stale");});
  Run("reserved source cannot merge or expire",()=>{var r=new DropRegistry();long a=r.Spawn("x",4,10,0,0,0);r.Spawn("x",3,10,.1,0,0);r.TryReserve(a,2,0,out var t);Check(r.MergeNearby(0,1,2)==0,"reserved merge");Check(r.Expire(100,1)==1&&Count(r,a)==4,"reserved expiry");Check(r.Cancel(t,101)&&r.Expire(103,1)==1,"cancel expiry");});
  Run("zero acceptance and return delay",()=>{var r=new DropRegistry();long a=r.Spawn("x",5,10,0,0,0);r.TryReserve(a,5,0,out var t);Check(r.TryCommit(t,(k,v)=>0,2,.5,out var n)&&n==0&&Count(r,a)==5,"zero");Check(!r.TryReserve(a,1,2.25,out _)&&r.TryReserve(a,1,2.5,out _),"delay");});
  Run("sink fault leaves reservation and count",()=>{var r=new DropRegistry();long a=r.Spawn("x",5,10,0,0,0);r.TryReserve(a,2,0,out var t);try{r.TryCommit(t,(k,v)=>throw new Exception("sink failed"),1,0,out _);throw new Exception("accepted");}catch(Exception e){Check(e.Message=="sink failed","exception");}Check(Count(r,a)==5&&!r.TryReserve(a,2,1,out _)&&r.Cancel(t,1),"preserved");});
  Run("foreign ticket cannot commit",()=>{var a=new DropRegistry();var b=new DropRegistry();long x=a.Spawn("x",2,2,0,0,0),y=b.Spawn("x",2,2,0,0,0);a.TryReserve(x,1,0,out var ta);b.TryReserve(y,1,0,out _);Check(!b.TryCommit(ta,(k,v)=>throw new Exception("foreign"),0,0,out _),"foreign");});
  Run("reentrant mutation rejected",()=>{var r=new DropRegistry();long x=r.Spawn("x",2,2,0,0,0);r.TryReserve(x,1,0,out var t);try{r.TryCommit(t,(key,n)=>{r.Spawn("x",1,1,0,0,0);return n;},1,0,out _);throw new Exception("accepted");}catch(InvalidOperationException){}Check(Count(r,x)==2&&r.DropCount==1&&r.Cancel(t,1),"guard");});
  Run("stress conservation and capacity",()=>{var r=new DropRegistry();var rng=new Random(42);for(int i=0;i<1000;i++)r.Spawn(i%2==0?"a":"b",rng.Next(1,11),10,rng.NextDouble()*20,rng.NextDouble()*20,0);int start=Sum(r);for(int i=0;i<100;i++)Check(r.MergeNearby(i,1,17,.1)<=17,"budget");Check(Sum(r)==start,"conservation");var list=new List<DropSnapshot>();r.CopySnapshots(list);foreach(var d in list)Check(d.Count>0&&d.Count<=d.Capacity,"cap");});
  Run("invalid sink amount not committed",()=>{var r=new DropRegistry();long x=r.Spawn("x",2,2,0,0,0);r.TryReserve(x,1,0,out var t);try{r.TryCommit(t,(k,v)=>v+1,1,0,out _);throw new Exception("accepted");}catch(InvalidOperationException){}Check(Count(r,x)==2&&r.Cancel(t,1),"unchanged");});
  Console.WriteLine("TOTAL "+n+" PASS");
 }
}
