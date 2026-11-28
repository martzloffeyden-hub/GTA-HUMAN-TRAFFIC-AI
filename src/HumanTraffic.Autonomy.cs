// Human Traffic AI V3 — spontaneous street scenes, no player provocation needed.
// GTA V Legacy + ScriptHookVDotNet 3.7; original game-only traffic logic.
using System;
using GTA;
using GTA.Math;
using GTA.Native;

namespace HumanTrafficAI
{
  public sealed partial class HumanTrafficScript
  {
    private void RunAutonomousDirector(Ped player,int now)
    {
      int interval=config.EnableAdaptiveBudget?
        LivingRoadPolicy.SceneDelay(config.Mode,actors.Count):AutonomousTrafficPolicy.IntervalMs(config.Mode);
      nextAutoSceneAt=now+interval+rng.Next(0,Math.Max(400,interval/3));
      TrafficActor chosen=null;
      Vehicle chosenCar=null;
      Ped chosenDriver=null;
      float bestScore=float.MinValue;
      foreach(TrafficActor a in actors.Values)
      {
        Vehicle v=Entity.FromHandle(a.VehicleHandle) as Vehicle;
        if(!Eligible(v,player) || v.EngineHealth<450f)continue;
        Ped driver=Driver(v);
        if(driver==null || driver.Handle!=a.PedHandle)continue;
        float distance=(float)Math.Sqrt(Sq(v.Position,player.Position));
        bool mission=Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY,v.Handle);
        bool emergency=(int)v.ClassType==18 || (int)v.ClassType==19;
        if(!AutonomousTrafficPolicy.ShouldSelect(distance,mission,
          emergency,true,now,a.LastAutonomousAt,config.Mode))continue;
        float score=120f-Math.Abs(distance-35f)*2.2f+
          rng.Next(90)+a.Memory.Profile.Aggression*0.22f;
        if(score>bestScore)
        {
          chosen=a;chosenCar=v;chosenDriver=driver;bestScore=score;
        }
      }
      if(chosen==null){autoNoCandidate++;return;}
      TrafficSignals s=Perceive(chosenCar,player,chosen);
      AutonomousScene scene=AutonomousTrafficPolicy.Select(
        chosen.Memory.Profile,config.Mode,s.CurrentSpeed,s.DistanceAhead,
        s.DistanceBehind,s.AtTrafficSignal,s.Rain,rng.Next(100));
      if(config.EnableFlowDynamics)
        scene=LivingRoadPolicy.VariedScene(scene,chosen.LastAutonomousScene,
          chosen.AutonomousRepeatCount,chosen.Memory.Profile,s);
      if(scene==AutonomousScene.None){autoSkippedBlocked++;return;}
      bool performed=false;
      try{performed=PlayAutonomousScene(chosen,chosenCar,chosenDriver,s,scene,now);}
      catch(Exception ex)
      {
        autoSkippedBlocked++;
        if(config.DebugLogging)Log("AUTO_SCENE_ERROR "+ex);
        return;
      }
      if(!performed){autoSkippedBlocked++;return;}
      chosen.LastAutonomousAt=now;
      chosen.AutonomousRepeatCount=chosen.LastAutonomousScene==scene?
        chosen.AutonomousRepeatCount+1:0;
      chosen.LastAutonomousScene=scene;
      chosen.AutonomousSceneCount++;
      autoSceneCount++;
      lastSceneName=scene.ToString();
      recentActionLabel=chosen.Memory.Profile.Name+" / "+scene;
      lastRecentActionAt=now;
      if(config.DebugLogging)
        Log("AUTO_SCENE "+scene+" profile="+chosen.Memory.Profile.Name+
          " speed="+s.CurrentSpeed.ToString("F1",System.Globalization.CultureInfo.InvariantCulture)+
          " ahead="+s.DistanceAhead.ToString("F1",System.Globalization.CultureInfo.InvariantCulture));
    }

    private bool AutoBlink(TrafficActor a,Vehicle v,bool both,int now)
    {
      if(a.IndicatorLit || v==null || !v.Exists())return false;
      bool left=a.Memory.Profile.Id%2==0;
      Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS,v.Handle,left,true);
      if(both)
        Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS,v.Handle,!left,true);
      a.IndicatorLit=true;a.IndicatorLeft=left;
      a.IndicatorOffAt=now+1900+rng.Next(900);
      a.LastReactionAt=now;
      autoSignals++;totalVisibleReactions++;
      return true;
    }

    private bool AutoHorn(TrafficActor a,Vehicle v,int now,int duration)
    {
      if(!config.AllowHorn || a==null || v==null ||
         !v.Exists() || now<a.HornCoolDown)return false;
      v.SoundHorn(Math.Max(200,Math.Min(1100,duration)));
      a.HornCoolDown=now+2700+rng.Next(1200);
      a.LastReactionAt=now;
      a.LastHornAt=now;
      totalHorns++;autoHornCount++;totalVisibleReactions++;
      return true;
    }

    private bool AutoTemporary(TrafficActor a,Ped driver,Vehicle v,
      TrafficSignals s,int now,int action,int duration)
    {
      if(!config.AllowTempBraking || a.PendingRecoverAt>0 ||
         s.AtTrafficSignal || s.Rain || v==null || driver==null)return false;
      if(action==24 &&
         !AutonomousTrafficPolicy.MayBrake(s.CurrentSpeed,
           s.DistanceAhead,s.DistanceBehind,s.AtTrafficSignal,s.Rain))return false;
      if(action==9 &&
         !AutonomousTrafficPolicy.MayAccelerate(s.CurrentSpeed,
           s.DistanceAhead,s.AtTrafficSignal,s.Rain))return false;
      Function.Call(Hash.TASK_VEHICLE_TEMP_ACTION,
        driver.Handle,v.Handle,action,duration);
      a.PendingRecoverAt=now+duration+250;
      a.PendingRecoverSpeed=action==9?
        (config.Mode==TrafficMode.Chaos?29f:23f):12f;
      a.LastActionTick=now;a.LastReactionAt=now;
      totalTempActions++;totalVisibleReactions++;
      if(action==24)autoBrakeCount++;
      else autoAccelerations++;
      return true;
    }

    private bool PlayAutonomousScene(TrafficActor a,Vehicle car,Ped driver,
      TrafficSignals s,AutonomousScene scene,int now)
    {
      bool acted=false;
      switch(scene)
      {
        case AutonomousScene.HornExchange:
          acted=AutoHorn(a,car,now,650+rng.Next(450));
          if(!acted)acted=AutoBlink(a,car,false,now);
          if(acted)InviteAutoResponse(a,car,now);
          break;
        case AutonomousScene.Hesitation:
          acted=AutoTemporary(a,driver,car,s,now,24,480+rng.Next(280));
          if(acted)AutoBlink(a,car,false,now);
          else acted=AutoBlink(a,car,false,now);
          break;
        case AutonomousScene.QuickDeparture:
          acted=AutoTemporary(a,driver,car,s,now,9,550+rng.Next(300));
          if(!acted)acted=AutoBlink(a,car,false,now);
          break;
        case AutonomousScene.CourtesySignals:
          acted=AutoBlink(a,car,false,now);
          if(!acted)acted=AutoHorn(a,car,now,250);
          break;
        case AutonomousScene.ImpatientFlashes:
          acted=AutoBlink(a,car,true,now);
          if(AutoHorn(a,car,now,450+rng.Next(300)))acted=true;
          if(acted)InviteAutoResponse(a,car,now);
          break;
        case AutonomousScene.CautiousPulse:
          acted=AutoTemporary(a,driver,car,s,now,24,380+rng.Next(180));
          if(!acted)acted=AutoBlink(a,car,true,now);
          break;
      }
      // In Balanced/Chaos, roughly two thirds of other solo actions
      // become NPC-to-NPC scenes too. No player participation required.
      if(acted && scene!=AutonomousScene.HornExchange &&
         scene!=AutonomousScene.ImpatientFlashes &&
         config.Mode!=TrafficMode.Realistic && rng.Next(100)<68)
        InviteAutoResponse(a,car,now);
      return acted;
    }

    // Nearby NPC answers a short time later: a coordinated scene visible
    // in the open world even if the player never honks.
    private void InviteAutoResponse(TrafficActor source,Vehicle vehicle,int now)
    {
      TrafficActor partner=null;
      float bestSq=26f*26f;
      foreach(TrafficActor a in actors.Values)
      {
        if(a.VehicleHandle==source.VehicleHandle ||
           now-a.LastAutonomousAt<6500 || a.PendingHornAt>0)continue;
        Vehicle v=Entity.FromHandle(a.VehicleHandle) as Vehicle;
        if(v==null || !v.Exists() || v.EngineHealth<450f)continue;
        float sq=Sq(vehicle.Position,v.Position);
        if(sq>bestSq || sq<5f*5f)continue;
        Ped d=Driver(v);
        if(d==null || d.Handle!=a.PedHandle)continue;
        if(config.ProtectMissions &&
          Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY,v.Handle))continue;
        if((int)v.ClassType==18 || (int)v.ClassType==19)continue;
        partner=a;bestSq=sq;
      }
      if(partner==null)return;
      partner.PendingReplyKind=config.EnableSocialReply?
        LivingRoadPolicy.Reply(partner.Memory.Profile,
          bestSq<18f*18f,false,config.Mode):CourtesyReply.HornAndIndicator;
      if(partner.PendingReplyKind==CourtesyReply.None)return;
      partner.PendingHornAt=now+500+rng.Next(900);
      partner.LastAutonomousAt=now;
      autoPairs++;
    }

    private void UpdateAutonomousTransitions(Ped player,int now)
    {
      foreach(TrafficActor a in actors.Values)
      {
        if(a.PendingHornAt>0 && now>=a.PendingHornAt)
        {
          a.PendingHornAt=0;
          Vehicle car=Entity.FromHandle(a.VehicleHandle) as Vehicle;
          if(Eligible(car,player) && Sq(car.Position,player.Position)<100f*100f)
          {
            if(a.PendingReplyKind==CourtesyReply.Indicator)
            {
              if(AutoBlink(a,car,false,now))courtesyReplies++;
            }
            else if(a.PendingReplyKind==CourtesyReply.Horn)
            {
              if(AutoHorn(a,car,now,320+rng.Next(420)))courtesyReplies++;
            }
            else if(a.PendingReplyKind==CourtesyReply.HornAndIndicator)
            {
              bool answered=AutoHorn(a,car,now,320+rng.Next(420));
              if(AutoBlink(a,car,false,now))answered=true;
              if(answered)courtesyReplies++;
            }
          }
          a.PendingReplyKind=CourtesyReply.None;
        }
        if(a.PendingRecoverAt>0 && now>=a.PendingRecoverAt)
        {
          a.PendingRecoverAt=0;
          Vehicle car=Entity.FromHandle(a.VehicleHandle) as Vehicle;
          if(!Eligible(car,player))continue;
          Ped driver=Driver(car);
          if(driver==null || driver.Handle!=a.PedHandle)continue;
          try
          {
            DriverProfile profile=a.Memory.Profile;
            int drivingFlags=profile.Law>50?786603:786468;
            Function.Call(Hash.TASK_VEHICLE_DRIVE_WANDER,
              driver.Handle,car.Handle,a.PendingRecoverSpeed,drivingFlags);
            a.WanderAssigned=true;
            a.LastApplied=now;
            a.NextWanderAt=now+26000;
            autoRecoveryCount++;
          }
          catch(Exception ex){if(config.DebugLogging)Log("AUTO_RECOVER "+ex.Message);}
        }
      }
    }

    private void ReleaseAutonomousActor(TrafficActor a)
    {
      if(a==null)return;
      try
      {
        Vehicle car=Entity.FromHandle(a.VehicleHandle) as Vehicle;
        if(car!=null && car.Exists())
        {
          Ped d=Driver(car);
          if(d!=null && d.Handle==a.PedHandle)
          {
            if(a.IndicatorLit)
            {
              Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS,car.Handle,false,false);
              Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS,car.Handle,true,false);
            }
            if(a.PendingRecoverAt>0 &&
               !Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY,car.Handle))
              Function.Call(Hash.TASK_VEHICLE_DRIVE_WANDER,
                d.Handle,car.Handle,14f,786603);
          }
        }
      }
      catch(Exception ex){if(config.DebugLogging)Log("RELEASE_NPC "+ex.Message);}
      a.PendingHornAt=0;
      a.PendingRecoverAt=0;
      a.PendingReplyKind=CourtesyReply.None;
      a.IndicatorLit=false;
    }

    private void ClearPendingAutonomy()
    {
      foreach(TrafficActor actor in actors.Values)
          ReleaseAutonomousActor(actor);
      ClearRoadLaw();
    }
  }
}