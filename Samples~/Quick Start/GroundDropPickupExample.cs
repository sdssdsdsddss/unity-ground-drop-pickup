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
