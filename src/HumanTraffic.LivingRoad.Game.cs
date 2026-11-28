// Human Traffic AI V4 - independent road behavior observer.
// Acts only on pre-existing, eligible ambient traffic; never spawns vehicles.
using System;
using GTA;
using GTA.Native;
namespace HumanTrafficAI
{
  public sealed partial class HumanTrafficScript
  {
    private int nextTurnProbe, turnCursor, turnsSignalled, courtesyReplies;
    private int flowSlowdowns, hornSuppressed, driverBudgetTicks;
    private int decisionsSavedByGovernor;
    private void UpdateNaturalTurnSignals(Ped player,int now)
    {
      if(!config.EnableTurnSignals || now<nextTurnProbe || liveKeys.Count==0)return;
      nextTurnProbe=now+850;
      int checks=Math.Min(config.TurnChecksPerCycle,liveKeys.Count);
      for(int i=0;i<checks;i++)
      {
        if(turnCursor>=liveKeys.Count)turnCursor=0;
        int key=liveKeys[turnCursor++];
        TrafficActor a;
        if(!actors.TryGetValue(key,out a))continue;
        try
        {
          Vehicle car=Entity.FromHandle(key) as Vehicle;
          if(!Eligible(car,player))continue;
          Ped driver=Driver(car);
          if(driver==null || driver.Handle!=a.PedHandle)continue;
          float heading=car.Heading;
          if(a.LastHeadingAt>0 && now-a.LastHeadingAt<4800 &&
             Sq(car.Position,player.Position)<105f*105f)
          {
            float turn=LivingRoadPolicy.HeadingChange(a.LastHeading,heading);
            float speed=car.Speed;
            bool light=Function.Call<bool>(Hash.IS_VEHICLE_STOPPED_AT_TRAFFIC_LIGHTS,car.Handle);
            if(LivingRoadPolicy.TurnIndicator(turn,speed,now-a.LastReactionAt,
                a.IndicatorLit,light))
            {
              bool left=turn<0f;
              Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS,car.Handle,left,true);
              a.IndicatorLit=true;
              a.IndicatorLeft=left;
              a.IndicatorOffAt=now+1200+rng.Next(700);
              a.LastReactionAt=now;
              turnsSignalled++;
              totalVisibleReactions++;
            }
          }
          a.LastHeading=heading;
          a.LastHeadingAt=now;
        }
        catch(Exception ex)
        {
          if(config.DebugLogging)Log("TURN_PROBE "+ex.Message);
        }
      }
    }
    private void ResetV4Diagnostics()
    {
      turnCursor=0;
      nextTurnProbe=0;
      foreach(TrafficActor a in actors.Values){a.LastHeadingAt=0;a.LastCruiseTarget=0f;}
    }
  }
}
