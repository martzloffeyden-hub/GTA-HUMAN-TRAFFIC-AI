// Human Traffic AI V3 - autonomous NPC choreography and obvious driver behaviors.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Windows.Forms;
using GTA;
using GTA.Math;
using GTA.Native;
using GTA.UI;

namespace HumanTrafficAI
{
  internal sealed class TrafficConfig
  {
    public bool Enabled=true, Notifications=true, DebugLogging=false, ProtectMissions=true,
      IgnoreEmergencyVehicles=true, AllowHorn=true, AllowTempBraking=true,
      OverrideAmbientWander=true, AlwaysShowHUD=false, AutonomousScenes=true;
    public bool EnableFlowDynamics=true,EnableTurnSignals=true,
      EnableAdaptiveBudget=true,EnableSocialReply=true,RoadLaw=true,ShowSpeedLimit=true;
    public TrafficMode Mode=TrafficMode.Balanced;
    public float Radius=135f;
    public int MaxDrivers=42, ScanIntervalMs=1400, DecisionIntervalMs=2000,
      ActiveMs=22000, MaxNeighborsToCheck=24, MaxDecisionsPerTick=4,
      MaxControlledWander=17, DrivingControlChancePercent=75;
    public float StrongReactionRadius=88f;
    public int TurnChecksPerCycle=14;

    public static TrafficConfig Load()
    {
      var x=new TrafficConfig();
      ScriptSettings c=ScriptSettings.Load(@"scripts\HumanTrafficAI.ini");
      string mode=c.GetValue("General","DefaultMode","Balanced");
      if(mode.Equals("Chaos",StringComparison.OrdinalIgnoreCase))x.Mode=TrafficMode.Chaos;
      else if(mode.Equals("Realistic",StringComparison.OrdinalIgnoreCase))x.Mode=TrafficMode.Realistic;
      x.Enabled=c.GetValue("General","Enabled",true);
      x.Notifications=c.GetValue("General","Notifications",true);
      x.DebugLogging=c.GetValue("General","DebugLogging",false);
      x.AlwaysShowHUD=c.GetValue("General","AlwaysShowHUD",false);
      x.ProtectMissions=c.GetValue("Safety","ProtectMissions",true);
      x.IgnoreEmergencyVehicles=c.GetValue("Safety","IgnoreEmergencyVehicles",true);
      x.AllowHorn=c.GetValue("Behavior","AllowHorn",true);
      x.AllowTempBraking=c.GetValue("Behavior","AllowTempBraking",true);
      x.OverrideAmbientWander=c.GetValue("Behavior","OverrideAmbientWander",true);
      x.AutonomousScenes=c.GetValue("Autonomous","Enabled",true);
      x.Radius=Bound(GetFloat(c,"Performance","RadiusMeters",135f),55f,210f);
      x.MaxDrivers=Bound(c.GetValue("Performance","MaxDrivers",42),12,65);
      x.ScanIntervalMs=Bound(c.GetValue("Performance","ScanIntervalMs",1400),700,6000);
      x.DecisionIntervalMs=Bound(c.GetValue("Performance","DecisionIntervalMs",2000),900,6000);
      x.ActiveMs=Bound(c.GetValue("Performance","ForgetAfterMs",22000),5000,60000);
      x.MaxNeighborsToCheck=Bound(c.GetValue("Performance","MaxNeighborsToCheck",24),8,40);
      x.MaxDecisionsPerTick=Bound(c.GetValue("Performance","MaxDecisionsPerTick",4),1,6);
      x.MaxControlledWander=Bound(c.GetValue("Behavior","MaxControlledWander",17),3,35);
      x.DrivingControlChancePercent=Bound(c.GetValue("Behavior","DrivingControlChancePercent",75),0,100);
      x.StrongReactionRadius=Bound(GetFloat(c,"Behavior","StrongReactionRadiusMeters",88f),30f,130f);
      x.EnableFlowDynamics=c.GetValue("LivingRoad","FlowDynamics",true);
      x.RoadLaw=c.GetValue("RoadLaw","Enabled",true);
      x.ShowSpeedLimit=c.GetValue("RoadLaw","ShowSpeedLimit",true);
      x.EnableTurnSignals=c.GetValue("LivingRoad","NaturalTurnSignals",true);
      x.EnableAdaptiveBudget=c.GetValue("LivingRoad","AdaptiveDirector",true);
      x.EnableSocialReply=c.GetValue("LivingRoad","SocialReplies",true);
      x.TurnChecksPerCycle=Bound(c.GetValue("LivingRoad","TurnChecksPerCycle",14),4,30);
      return x;
    }
    public static int Bound(int v,int a,int b){return Math.Max(a,Math.Min(b,v));}
    public static float Bound(float v,float a,float b){return float.IsNaN(v)||float.IsInfinity(v)?a:Math.Max(a,Math.Min(b,v));}
    private static float GetFloat(ScriptSettings c,string group,string key,float fallback)
    {
      string value=c.GetValue(group,key,fallback.ToString(CultureInfo.InvariantCulture));
      float result;
      if(float.TryParse(value,NumberStyles.Float,CultureInfo.InvariantCulture,out result)&&!float.IsNaN(result)&&!float.IsInfinity(result))return result;
      if(float.TryParse(value,NumberStyles.Float,CultureInfo.CurrentCulture,out result)&&!float.IsNaN(result)&&!float.IsInfinity(result))return result;
      return fallback;
    }
  }

  internal sealed class TrafficActor
  {
    public int VehicleHandle,PedHandle,LastSeen,LastApplied,LastDecision,HornCoolDown;
    public float LastSpeed,LastCruiseTarget,LastHeading;
    public int LastHeadingAt,LastHornAt=-15000,AutonomousRepeatCount;
    public AutonomousScene LastAutonomousScene=AutonomousScene.None;
    public CourtesyReply PendingReplyKind=CourtesyReply.None;
    public bool WanderAssigned;
    public int NextWanderAt;
    public int LastReactionAt;
    public int LastActionTick;
    public bool IndicatorLit;
    public int IndicatorOffAt;
    public bool IndicatorLeft;
    public int LastAutonomousAt=-60000, PendingHornAt, PendingRecoverAt;
    public float PendingRecoverSpeed;
    public int AutonomousSceneCount;
    public DriverMemory Memory;
    public DriverAction LastVisibleAction;
    public TrafficEvent LastVisibleEvent;
  }

  public sealed partial class HumanTrafficScript : Script
  {
    private readonly Dictionary<int,TrafficActor> actors=new Dictionary<int,TrafficActor>();
    private readonly Random rng=new Random();
    private TrafficConfig config;
    private bool enabled,displayHUD,disabledByError;
    private int nextScan, nextHud, cursor, nextLog, hudVisibleUntil;
    private int lastTickAt, appliedCount, totalDecisions, totalHorns, skippedMission, errorCount;
    private int totalWander, totalTempActions, liveWander, nextActivityLog, totalVisibleReactions;
    private int lastRecentActionAt;
    private string recentActionLabel="";
    private int nextAutoSceneAt, autoSceneCount,
      autoHornCount, autoBrakeCount, autoAccelerations, autoSignals,
      autoPairs, autoRecoveryCount, autoNoCandidate, autoSkippedBlocked;
    private string lastSceneName="";
    private string lastIssue;
    private readonly List<int> liveKeys=new List<int>();
    private bool modeKeyHeld, toggleKeyHeld, inspectorKeyHeld;

    public HumanTrafficScript()
    {
      Interval=180;
      config=TrafficConfig.Load();
      enabled=config.Enabled;
      displayHUD=config.AlwaysShowHUD;
      Tick+=OnTick;
      KeyDown+=OnKey;
      KeyUp+=OnKeyUp;
      Aborted+=OnAbort;
      Log("INIT V4 mode="+config.Mode+" autonomous="+config.AutonomousScenes+" profiles="+ProfileCatalog.All.Length+
          " radius="+config.Radius+" drivers="+config.MaxDrivers+
          " wanderDefault="+config.OverrideAmbientWander+
          " decisionsPerTick="+config.MaxDecisionsPerTick);
      if(enabled&&config.Notifications)
        Notify("~b~Human Traffic AI V4~w~ : living traffic | ~y~U~w~ mode | ~y~O~w~ OFF | ~y~I~w~ inspector");
    }

    private static void Notify(string msg){Notification.PostTicker(msg,false);}
    private static float Sq(Vector3 a,Vector3 b)
    {
      float x=a.X-b.X,y=a.Y-b.Y,z=a.Z-b.Z;
      return x*x+y*y+z*z;
    }
    private static float FlatDot(Vector3 delta,Vector3 forward)
    {
      return delta.X*forward.X+delta.Y*forward.Y;
    }
    private string ModeName()
    {
      return config.Mode==TrafficMode.Balanced?"Balanced":
          config.Mode==TrafficMode.Realistic?"Realistic":"Chaos";
    }
    private void Log(string msg)
    {
      try {
        string path=@"scripts\HumanTrafficAI.log";
        if(File.Exists(path) && new FileInfo(path).Length>3*1024*1024)
          File.Move(path,path+".old");
        File.AppendAllText(path,DateTime.Now.ToString("s")+" "+msg+Environment.NewLine);
      } catch { }
    }
    private bool Eligible(Vehicle v,Ped player)
    {
      if(v==null||!v.Exists())return false;
      if(player.CurrentVehicle!=null && player.CurrentVehicle.Handle==v.Handle)return false;
      int type=(int)v.ClassType;
      if(type==13 || type==14 || type==15 || type==16 || type==21)return false;
      if(config.IgnoreEmergencyVehicles && (type==18 || type==19))return false;
      if(config.ProtectMissions && Function.Call<bool>(Hash.IS_ENTITY_A_MISSION_ENTITY,v.Handle))
      {skippedMission++;return false;}
      return true;
    }
    private Ped Driver(Vehicle v)
    {
      if(v==null||!v.Exists())return null;
      Ped p=v.GetPedOnSeat(VehicleSeat.Driver);
      if(p==null||!p.Exists()||Function.Call<bool>(Hash.IS_PED_A_PLAYER,p.Handle))
        return null;
      if(p.IsDead)return null;
      return p;
    }
    private void ScanVehicles(Ped player,int now)
    {
      Vector3 playerPos=player.Position;
      Vehicle[] nearby=World.GetNearbyVehicles(playerPos,config.Radius);
      int considered=0;
      foreach(Vehicle v in nearby)
      {
        if(++considered>170)break;
        if(!Eligible(v,player))continue;
        Ped driver=Driver(v);
        if(driver==null)continue;
        TrafficActor a;
        if(actors.TryGetValue(v.Handle,out a))
        {
          if(a.PedHandle!=driver.Handle){ReleaseAutonomousActor(a);actors.Remove(v.Handle);}
          else{a.LastSeen=now;continue;}
        }
        if(actors.Count>=config.MaxDrivers)continue;
        a=new TrafficActor {
          VehicleHandle=v.Handle,PedHandle=driver.Handle,
          LastSeen=now,LastDecision=now-rng.Next(400,config.DecisionIntervalMs),
          NextWanderAt=now+rng.Next(100,1100),
          Memory=new DriverMemory {
            Profile=ProfileCatalog.Choose(rng,(int)v.ClassType,(int)config.Mode),
            Mood=rng.Next(-20,25),Stress=rng.Next(0,20)
          },
          LastSpeed=v.Speed
        };
        actors[v.Handle]=a;
        if(config.DebugLogging)
          Log("ASSIGN "+v.Handle+" ped="+driver.Handle+" profile="+a.Memory.Profile);
      }
      var purge=new List<int>();
      foreach(var pair in actors)
      {
        TrafficActor a=pair.Value;
        if(now-a.LastSeen>config.ActiveMs)purge.Add(pair.Key);
        else if(a.LastSeen>now+5000)purge.Add(pair.Key);
      }
      foreach(int key in purge)
      {
        TrafficActor a;
        if(actors.TryGetValue(key,out a))ReleaseAutonomousActor(a);
        actors.Remove(key);
      }
      liveWander=0;
      foreach(TrafficActor a in actors.Values)if(a.WanderAssigned)liveWander++;
      liveKeys.Clear();
      foreach(int key in actors.Keys)liveKeys.Add(key);
    }

    private TrafficSignals Perceive(Vehicle vehicle,Ped player,TrafficActor actor)
    {
      var s=new TrafficSignals();
      Vector3 origin=vehicle.Position;
      s.CurrentSpeed=vehicle.Speed;
      s.Night=Function.Call<int>(Hash.GET_CLOCK_HOURS)>=21 ||
              Function.Call<int>(Hash.GET_CLOCK_HOURS)<6;
      s.Rain=Function.Call<float>(Hash.GET_RAIN_LEVEL)>0.25f;
      s.AtTrafficSignal=Function.Call<bool>(Hash.IS_VEHICLE_STOPPED_AT_TRAFFIC_LIGHTS,vehicle.Handle);
      s.FastRoad=s.CurrentSpeed>20f;
      s.SuddenBrake=actor.LastSpeed-s.CurrentSpeed>6f;
      actor.LastSpeed=s.CurrentSpeed;

      Vehicle playerCar=player.CurrentVehicle;
      if(playerCar!=null&&playerCar.Exists()&&
         Sq(playerCar.Position,origin)<30f*30f)
        s.PlayerHonk=Function.Call<bool>(Hash.IS_HORN_ACTIVE,playerCar.Handle);
      Vehicle[] near=World.GetNearbyVehicles(origin,26f);
      Vector3 forward=vehicle.ForwardVector;
      float ahead=999f,behind=999f;
      int checkedCount=0,nearCount=0;
      foreach(Vehicle other in near)
      {
        if(++checkedCount>config.MaxNeighborsToCheck)break;
        if(other==null||!other.Exists()||other.Handle==vehicle.Handle)continue;
        Vector3 p=other.Position;
        float d2=Sq(p,origin);
        if(d2>26f*26f)continue;
        nearCount++;
        float dist=(float)Math.Sqrt(d2);
        float along=FlatDot(p-origin,forward);
        if(along>0.6f&&along/dist>0.55f&&dist<ahead)ahead=dist;
        else if(along< -0.6f && -along/dist>0.55f&&dist<behind)behind=dist;
        if(dist<17f && other.EngineHealth<400f)s.NearCrash=true;
        if(dist<24f&&Function.Call<bool>(Hash.IS_VEHICLE_SIREN_ON,other.Handle))s.Siren=true;
        if(dist<20f&&Function.Call<bool>(Hash.IS_HORN_ACTIVE,other.Handle))s.OtherHonk=true;
        // Mood contagion: NPCs remember recent reactions of nearby managed NPCs.
        TrafficActor otherActor;
        if(dist<18f && actors.TryGetValue(other.Handle,out otherActor) &&
           Game.GameTime-otherActor.LastDecision<5000)
        {
          if(otherActor.LastVisibleAction==DriverAction.Horn ||
             otherActor.LastVisibleAction==DriverAction.Challenge)
             s.OtherHonk=true;
          if(otherActor.LastVisibleAction==DriverAction.Yield ||
             otherActor.LastVisibleAction==DriverAction.Detour)
             s.OtherDriver=true;
        }
      }
      s.NearbyCars=nearCount;
      s.DistanceAhead=ahead;
      s.DistanceBehind=behind;
      s.Tailgated=behind<6f;
      s.Blocked=ahead<10f && s.CurrentSpeed<3.8f && !s.AtTrafficSignal;
      s.Jam=nearCount>=3 && s.CurrentSpeed<5f && !s.AtTrafficSignal;
      s.OtherDriver=s.OtherDriver || (nearCount>0 && ahead<16f);
      if(s.CurrentSpeed<1.8f && !s.AtTrafficSignal)
      {
        if(actor.Memory.StoppedSince==0)actor.Memory.StoppedSince=Game.GameTime;
      }
      else actor.Memory.StoppedSince=0;
      if(actor.Memory.StoppedSince>0 &&
         Game.GameTime-actor.Memory.StoppedSince>6500 &&
         ahead<16f)s.Blocked=true;
      return s;
    }

    private void Apply(Ped driver,Vehicle vehicle,TrafficActor actor,
      Decision decision,TrafficSignals signals,int now)
    {
      DriverProfile profile=actor.Memory.Profile;
      if(config.RoadLaw&&RoadLawOwns(vehicle.Handle))return; // police stop or siren in charge
      if(config.EnableFlowDynamics)
      {
        float target=LivingRoadPolicy.ContextSpeed(profile,signals,config.Mode,decision.CruiseSpeed);
        if(target<decision.CruiseSpeed-1.5f)flowSlowdowns++;
        decision.CruiseSpeed=(signals.NearCrash || signals.Siren || signals.DistanceAhead<10f)?
          target:LivingRoadPolicy.SmoothTarget(actor.LastCruiseTarget,target,5.5f);
        actor.LastCruiseTarget=decision.CruiseSpeed;
      }
      if(config.RoadLaw)RoadLawAdjust(vehicle,profile,decision);
      // Native GTA driving task parameters; keep existing route by default.
      Function.Call(Hash.SET_DRIVER_ABILITY,driver.Handle,
        TrafficConfig.Bound(profile.Skill/100f,0.15f,1.0f));
      Function.Call(Hash.SET_DRIVER_AGGRESSIVENESS,driver.Handle,
        TrafficConfig.Bound((profile.Aggression+actor.Memory.Resentment*0.15f)/110f,0f,1f));
      Function.Call(Hash.SET_DRIVE_TASK_DRIVING_STYLE,driver.Handle,decision.DrivingFlags);
      Function.Call(Hash.SET_DRIVE_TASK_CRUISE_SPEED,driver.Handle,decision.CruiseSpeed);

      // Unlike V1, V2 actually assigns a subset of nearby NPCs native drive
      // tasks. This makes their chosen speeds/styles observable, rather than
      // only setting parameters on an unrelated GTA ambient task.
      if(config.OverrideAmbientWander && now>=actor.NextWanderAt)
      {
        float playerDistance=(float)Math.Sqrt(Sq(vehicle.Position,
            Game.Player.Character.Position));
        bool firstTakeover=!actor.WanderAssigned;
        bool renewed=actor.WanderAssigned && now-actor.LastApplied>26000 &&
            VisibleDrivingPolicy.HasNoticeableResponse(decision.Event,decision.Action);
        if((firstTakeover || renewed) && (actor.WanderAssigned ||
           VisibleDrivingPolicy.ShouldControl(profile,config.Mode,
             config.DrivingControlChancePercent,signals.AtTrafficSignal,
             signals.DistanceAhead,signals.CurrentSpeed,playerDistance,
             config.StrongReactionRadius,liveWander,config.MaxControlledWander,
             rng.Next(100))))
        {
          if(!signals.AtTrafficSignal && signals.DistanceAhead>=9f &&
             signals.CurrentSpeed>=1.2f)
          {
            Function.Call(Hash.TASK_VEHICLE_DRIVE_WANDER,
              driver.Handle,vehicle.Handle,decision.CruiseSpeed,decision.DrivingFlags);
            if(firstTakeover){actor.WanderAssigned=true;liveWander++;}
            actor.LastApplied=now;
            actor.NextWanderAt=now+22000+rng.Next(3500);
            totalWander++;
          }
        }
        else
        {
          actor.NextWanderAt=now+10000+rng.Next(9000);
        }
      }
      // Brief reactions, only near the player and with individual cooldowns.
      int hornDuration=decision.HornMilliseconds;
      bool personalReaction=signals.PlayerHonk &&
          (decision.Action==DriverAction.Challenge ||
           decision.Action==DriverAction.Horn ||
           profile.Family==1 || profile.Family==2);
      if(hornDuration==0 && personalReaction)
          hornDuration=250+rng.Next(400);
      if(hornDuration==0 && decision.Action==DriverAction.Horn)
          hornDuration=230+rng.Next(370);
      bool contextHornOK=!config.EnableFlowDynamics ||
         LivingRoadPolicy.AllowHorn(profile,signals,config.Mode,now-actor.LastHornAt);
      if(config.AllowHorn && hornDuration>0 && !contextHornOK)hornSuppressed++;
      if(config.AllowHorn && hornDuration>0 &&
         now>actor.HornCoolDown && contextHornOK)
      {
        vehicle.SoundHorn(hornDuration);
        actor.LastHornAt=now;
        actor.HornCoolDown=now+
          (config.Mode==TrafficMode.Chaos?2400:3400)+rng.Next(1500);
        totalHorns++;
        totalVisibleReactions++;
        actor.LastReactionAt=now;
        recentActionLabel=profile.Name+" : HORN";
        lastRecentActionAt=now;
      }
      if(config.AllowTempBraking && decision.TempActionId>0 &&
          now-actor.LastActionTick>5000 &&
          signals.CurrentSpeed>2.5f && signals.CurrentSpeed<22f &&
          !signals.AtTrafficSignal && signals.DistanceAhead>7f &&
          (decision.Action==DriverAction.Brake || decision.Action==DriverAction.Hesitate))
      {
        // Use the tested GTA V brake action, not reverse/ram maneuvers.
        // HESITATE uses a mild brake pulse instead of the V1 temp-action 6.
        Function.Call(Hash.TASK_VEHICLE_TEMP_ACTION,driver.Handle,vehicle.Handle,
          24,Math.Max(300,Math.Min(750,decision.TempActionMs)));
        actor.LastActionTick=now;
        totalTempActions++;
        totalVisibleReactions++;
        recentActionLabel=profile.Name+" : BRAKING";
        lastRecentActionAt=now;
      }
      // Brief indicators make hesitation / letting others through readable
      // without forcing collisions or altering missions.
      if(!actor.IndicatorLit && now-actor.LastReactionAt>5000 &&
         signals.CurrentSpeed<17f && signals.DistanceAhead>8f &&
         (decision.Action==DriverAction.Yield ||
          decision.Action==DriverAction.Hesitate ||
          decision.Action==DriverAction.Detour ||
          decision.Action==DriverAction.Panic))
      {
        bool left=decision.Action==DriverAction.Detour;
        bool both=decision.Action==DriverAction.Panic;
        Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS,vehicle.Handle,left,true);
        if(both)
          Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS,vehicle.Handle,!left,true);
        actor.IndicatorLit=true;
        actor.IndicatorLeft=left;
        actor.IndicatorOffAt=now+1000+rng.Next(500);
        actor.LastReactionAt=now;
        totalVisibleReactions++;
        recentActionLabel=profile.Name+" : INDICATOR";
        lastRecentActionAt=now;
      }
      actor.LastVisibleAction=decision.Action;
      actor.LastVisibleEvent=decision.Event;
      actor.LastDecision=now;
      appliedCount++;
      totalDecisions++;
      if(config.DebugLogging && now>nextLog)
      {
        nextLog=now+1500;
        Log("DECISION "+profile.Name+" "+decision.Event+" -> "+decision.Action+
          " speed="+decision.CruiseSpeed.ToString("F1",CultureInfo.InvariantCulture)+
          " mood="+actor.Memory.Mood.ToString("F1",CultureInfo.InvariantCulture)+
          " nativeControl="+actor.WanderAssigned);
      }
    }

    private bool ProcessOne(Ped player,int now)
    {
      if(liveKeys.Count==0)return false;
      int attempts=0;
      while(attempts++<liveKeys.Count)
      {
        if(cursor>=liveKeys.Count)cursor=0;
        int key=liveKeys[cursor++];
        TrafficActor actor;
        if(!actors.TryGetValue(key,out actor))continue;
        if(now-actor.LastDecision<config.DecisionIntervalMs)continue;
        Vehicle v=Entity.FromHandle(key) as Vehicle;
        if(!Eligible(v,player)){ReleaseAutonomousActor(actor);actors.Remove(key);continue;}
        Ped d=Driver(v);
        if(d==null||d.Handle!=actor.PedHandle){ReleaseAutonomousActor(actor);actors.Remove(key);continue;}
        if(Sq(v.Position,player.Position)>config.Radius*config.Radius)continue;
        TrafficSignals signals=Perceive(v,player,actor);
        TrafficEvent ev=TrafficBrain.Sense(signals,actor.Memory,rng);
        Decision outcome=TrafficBrain.Think(actor.Memory,ev,signals,config.Mode,rng,now);
        Apply(d,v,actor,outcome,signals,now);
        return true;
      }
      return false;
    }

    private void DrawHUD(Ped player,int now)
    {
      if((!displayHUD && now>=hudVisibleUntil)||now<nextHud)return;
      nextHud=now+1700;
      TrafficActor closest=null;
      float best=float.MaxValue;
      foreach(TrafficActor actor in actors.Values)
      {
        Vehicle v=Entity.FromHandle(actor.VehicleHandle) as Vehicle;
        if(v==null||!v.Exists())continue;
        float dist=Sq(v.Position,player.Position);
        if(dist<best){closest=actor;best=dist;}
      }
      string text="~b~Human Traffic AI V4~w~ | "+ModeName()+
        " | NPCs "+actors.Count+" | active drivers "+liveWander+
        " | horns "+totalHorns+
        "~n~Decisions "+totalDecisions+" | reactions "+totalVisibleReactions+
        " | auto scenes "+autoSceneCount+
        " | turns "+turnsSignalled+" | replies "+courtesyReplies;
      if(closest!=null)
      {
        var profile=closest.Memory.Profile;
        text+="~n~Closest: "+profile.Name+
          " ["+ProfileCatalog.FamilyNames[profile.Family]+"]"+
          " | mood "+closest.Memory.Mood.ToString("F0",CultureInfo.InvariantCulture)+
          " | "+closest.LastVisibleEvent+" -> "+closest.LastVisibleAction;
      }
      if(now-lastRecentActionAt<5500 && recentActionLabel.Length>0)
        text+="~n~Last reaction: "+recentActionLabel;
      GTA.UI.Screen.ShowSubtitle(text,1500);
    }

    private void UpdateIndicators(int now)
    {
      foreach(TrafficActor actor in actors.Values)
      {
        if(!actor.IndicatorLit || now<actor.IndicatorOffAt)continue;
        actor.IndicatorLit=false;
        try
        {
          Vehicle v=Entity.FromHandle(actor.VehicleHandle) as Vehicle;
          if(v!=null && v.Exists())
          {
            Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS,v.Handle,false,false);
            Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS,v.Handle,true,false);
          }
        }
        catch(Exception ex){if(config.DebugLogging)Log("INDICATOR "+ex.Message);}
      }
    }

    private void ClearIndicators()
    {
      foreach(TrafficActor actor in actors.Values)
      {
        if(!actor.IndicatorLit)continue;
        actor.IndicatorLit=false;
        try
        {
          Vehicle v=Entity.FromHandle(actor.VehicleHandle) as Vehicle;
          if(v==null || !v.Exists())continue;
          Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS,v.Handle,false,false);
          Function.Call(Hash.SET_VEHICLE_INDICATOR_LIGHTS,v.Handle,true,false);
        }
        catch { }
      }
    }

    private void OnTick(object sender,EventArgs args)
    {
      if(!enabled||disabledByError||Game.IsPaused)return;
      try
      {
        Ped player=Game.Player.Character;
        if(player==null||!player.Exists())return;
        int now=Game.GameTime;
        float fps=Game.FPS;
        if(now<lastTickAt) // reload or new saved game
        {
          ClearIndicators();
          ClearPendingAutonomy();
          actors.Clear();liveKeys.Clear();cursor=0;nextScan=now;
          nextAutoSceneAt=now+2000;
        }
        lastTickAt=now;
        if(now>=nextScan)
        {
          nextScan=now+(config.EnableAdaptiveBudget?
            LivingRoadPolicy.FpsScanDelay(LivingRoadPolicy.ScanDelay(config.ScanIntervalMs,actors.Count),fps):config.ScanIntervalMs);
          ScanVehicles(player,now);
        }
        UpdateAutonomousTransitions(player,now);
        UpdateNaturalTurnSignals(player,now);
        if(config.RoadLaw)UpdateRoadLaw(player,now);
        if(config.AutonomousScenes && now>=nextAutoSceneAt)
            RunAutonomousDirector(player,now);
        // V1 processed one NPC every 180ms; busy traffic remained inert.
        // V2 cycles up to 4 drivers/tick without an unbounded loop.
        int budget=config.EnableAdaptiveBudget?
          LivingRoadPolicy.FpsBudget(LivingRoadPolicy.DecisionBudget(actors.Count,config.MaxDecisionsPerTick),fps):config.MaxDecisionsPerTick;
        if(budget<config.MaxDecisionsPerTick)decisionsSavedByGovernor+=config.MaxDecisionsPerTick-budget;
        driverBudgetTicks++;
        for(int i=0;i<budget;i++)
            if(!ProcessOne(player,now))break;
        UpdateIndicators(now);
        if(now>=nextActivityLog)
        {
          nextActivityLog=now+30000;
          Log("STATS mode="+config.Mode+" actors="+actors.Count+
              " wanderActive="+liveWander+" wanderTasks="+totalWander+
              " decisions="+totalDecisions+" horns="+totalHorns+
              " shortBrakes="+totalTempActions+" reactions="+totalVisibleReactions+
              " autonomous="+autoSceneCount+" hornAuto="+autoHornCount+
              " accelAuto="+autoAccelerations+" brakeAuto="+autoBrakeCount+
              " signalsAuto="+autoSignals+" pairsAuto="+autoPairs+
              " recovered="+autoRecoveryCount+" noCandidate="+autoNoCandidate+
              " turnSignals="+turnsSignalled+" socialReplies="+courtesyReplies+
              " flowSlows="+flowSlowdowns+" hornsPrevented="+hornSuppressed+
              " decisionsBudgetSaved="+decisionsSavedByGovernor+
              " errors="+errorCount);
        }
        DrawHUD(player,now);
      }
      catch(Exception ex)
      {
        errorCount++;
        lastIssue=ex.GetType().Name+": "+ex.Message;
        Log("ERROR "+ex);
        // Disable rather than rethrowing each frame or disturbing mission gameplay.
        disabledByError=true;
        ClearIndicators();
        ClearPendingAutonomy();
        actors.Clear();liveKeys.Clear();
        Notify("~r~Human Traffic AI in safe mode (error). See scripts/HumanTrafficAI.log");
      }
    }

    // Single-key bindings, no modifiers: U cycles the mode; O enables/disables.
    // Repeated key-down events do not cause additional actions while held.
    private void OnKey(object sender,KeyEventArgs e)
    {
      if(e.Control||e.Alt||e.Shift)return;
      if(e.KeyCode==Keys.O)
      {
        if(toggleKeyHeld)return;
        toggleKeyHeld=true;
        enabled=!enabled;
        disabledByError=false;
        ClearIndicators();
        ClearPendingAutonomy();
        actors.Clear();liveKeys.Clear();cursor=0;liveWander=0;
        nextAutoSceneAt=Game.GameTime+2000;
        if(enabled){nextScan=0;hudVisibleUntil=Game.GameTime+8000;}
        Notify(enabled?"~g~Human Traffic AI ON ~w~[O]":
                       "~r~Human Traffic AI OFF ~w~[O]");
        Log(enabled?"KEY O ENABLED":"KEY O DISABLED");
      }
      else if(e.KeyCode==Keys.U)
      {
        if(modeKeyHeld)return;
        modeKeyHeld=true;
        config.Mode=(TrafficMode)(((int)config.Mode+1)%3);
        ClearIndicators();
        ClearPendingAutonomy();
        actors.Clear();liveKeys.Clear();cursor=0;liveWander=0;nextScan=0;
        nextAutoSceneAt=Game.GameTime+1000;
        hudVisibleUntil=Game.GameTime+8000;
        Notify("~b~Human Traffic AI : "+ModeName()+" ~w~[U]");
        Log("KEY U MODE "+ModeName());
      }
      else if(e.KeyCode==Keys.I)
      {
        if(inspectorKeyHeld)return;
        inspectorKeyHeld=true;
        displayHUD=!displayHUD;
        hudVisibleUntil=Game.GameTime+6000;
        Notify(displayHUD?"~b~AI inspector: ON ~w~[I]":
                          "~b~AI inspector: HIDDEN ~w~[I]");
        Log("KEY I HUD "+displayHUD);
      }
    }

    private void OnKeyUp(object sender,KeyEventArgs e)
    {
      if(e.KeyCode==Keys.U)modeKeyHeld=false;
      if(e.KeyCode==Keys.O)toggleKeyHeld=false;
      if(e.KeyCode==Keys.I)inspectorKeyHeld=false;
    }
    private void OnAbort(object sender,EventArgs args)
    {
      ClearIndicators();
      ClearPendingAutonomy();
      actors.Clear();liveKeys.Clear();
      Log("STOP decisions="+totalDecisions+" horns="+totalHorns+
          " processed="+appliedCount+" missionSkipped="+skippedMission+
          " errors="+errorCount);
    }
  }
}