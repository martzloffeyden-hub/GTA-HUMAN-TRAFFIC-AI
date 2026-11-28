// Human Traffic AI — independent personality and decision core. No GTA references.
using System;
using System.Collections.Generic;
using System.Globalization;

namespace HumanTrafficAI
{
  public enum TrafficMode { Realistic=0, Balanced=1, Chaos=2 }
  public enum TrafficEvent {
    FreeFlow, Congestion, BlockedAhead, Tailgated, PlayerHorn,
    OtherHorn, NearCollision, WetRoad, NightTime, SirenNearby,
    SocialInteraction, HighSpeedRoad, TrafficSignal, SuddenBraking
  }
  public enum DriverAction {
    Cruise, Yield, Horn, SlowDown, Accelerate, Hesitate,
    Avoid, Panic, Challenge, Recover, Detour, Follow, Brake, Wait
  }
  public sealed class DriverProfile
  {
    public readonly int Id, Family, Variant;
    public readonly string Name;
    public readonly int Patience,Aggression,Skill,Law,Focus,Social,Unpredictability,Pace;
    public DriverProfile(int id,int family,int variant,string name,int patience,
      int aggression,int skill,int law,int focus,int social,int unpredictable,int pace)
    {
      Id=id;Family=family;Variant=variant;Name=name;
      Patience=patience;Aggression=aggression;Skill=skill;
      Law=law;Focus=focus;Social=social;Unpredictability=unpredictable;Pace=pace;
    }
    public override string ToString() {return Id.ToString("00")+" "+Name;}
  }

  public static class ProfileCatalog
  {
    public static readonly string[] FamilyNames=new string[] {
      "Classic","Aggressive","Impatient","Reckless","Absurd",
      "HeavyHaulers","Professionals","Enthusiasts","Strategists","Anxious",
      "Social","Distracted","RulesAttitude","Contextual","Unpredictable"
    };
    // Each profile has a distinct, hand-tuned combination of behavioral attributes.
    // Columns: family | variant | key | patience | aggression | skill | law | focus | social | volatility | pace.
    private const string ProfileData = @"0|0|Cautious|92|8|74|96|91|70|8|0
0|1|Experienced|79|17|95|82|93|65|7|6
0|2|Novice|69|10|34|90|65|55|25|-16
0|3|Relaxed|87|7|69|72|66|82|13|-3
1|0|Bitter|11|87|66|24|70|18|61|15
1|1|Provoker|20|93|71|12|71|22|87|24
1|2|Grudge|29|78|78|32|80|14|66|13
1|3|Hothead|9|97|43|15|47|10|94|21
2|0|Hurried|24|56|78|49|78|34|39|22
2|1|Honker|18|65|55|42|67|36|62|12
2|2|Opportunist|39|42|83|31|92|33|40|18
2|3|Stressed|18|24|58|66|54|36|57|7
3|0|RoadManiac|8|97|64|4|42|14|97|42
3|1|SpeedFan|38|73|87|17|81|32|51|40
3|2|Careless|21|62|37|21|37|34|81|32
3|3|Stuntman|13|91|78|5|67|17|98|39
4|0|ChronicallyIndecisive|38|9|44|77|41|50|84|-14
4|1|UTurnKing|25|30|51|46|53|18|95|2
4|2|AlwaysLost|46|7|32|86|34|58|79|-17
4|3|CompulsiveBraker|40|10|46|92|42|22|92|-22
5|0|CalmTrucker|85|14|94|83|85|58|12|-10
5|1|HurriedTrucker|27|49|82|66|81|24|44|8
5|2|FreightDriver|44|31|76|58|65|35|29|5
5|3|SiteDriver|59|43|78|52|71|27|48|-1
6|0|ImpatientCabbie|18|68|92|35|90|43|50|16
6|1|PrivateChauffeur|88|11|93|96|95|84|7|-3
6|2|BusDriver|91|9|90|97|91|65|6|-13
6|3|ExpressCourier|25|57|77|48|78|35|44|24
7|0|AmateurRacer|39|57|81|34|80|53|35|32
7|1|Collector|94|17|78|91|93|31|11|-7
7|2|Tuner|44|62|70|46|69|75|56|19
7|3|Competitive|21|79|87|24|85|27|63|29
8|0|Anticipator|83|12|94|91|98|56|9|7
8|1|Calculator|57|32|89|62|95|21|17|14
8|2|ShortcutSeeker|34|44|78|41|91|34|48|16
8|3|RouteOptimizer|59|27|92|69|94|39|15|12
9|0|Panicky|12|7|25|88|34|31|91|-24
9|1|Hesitant|45|9|38|94|56|43|63|-17
9|2|Impressionable|33|14|44|90|65|59|77|-12
9|3|OverlyCautious|99|3|75|100|96|30|18|-20
10|0|Helpful|92|4|80|94|83|100|7|-7
10|1|Sociable|64|21|71|72|75|96|22|3
10|2|Imitator|53|39|58|56|68|85|71|4
10|3|Touchy|32|72|62|49|72|43|83|14
11|0|Dreamer|79|6|55|85|23|64|56|-8
11|1|Inattentive|43|16|47|71|12|30|67|1
11|2|Observer|69|8|66|90|36|73|47|-16
11|3|Scatterbrained|55|7|39|82|17|59|76|-11
12|0|ModelDriver|98|3|86|100|98|64|1|-10
12|1|Selective|56|36|70|53|83|42|37|9
12|2|Rebel|15|83|76|3|69|17|77|23
12|3|PriorityOpportunist|41|49|86|32|94|38|35|14
13|0|WeatherSensitive|68|12|73|89|86|63|36|-4
13|1|NightCautious|77|16|81|95|88|52|17|-2
13|2|JamNervous|15|67|73|65|76|32|61|12
13|3|RushHourHurrier|21|54|74|56|72|36|58|19
14|0|Fickle|39|34|68|45|66|56|98|8
14|1|Impulsive|12|68|57|21|44|31|98|20
14|2|Moody|34|66|59|52|57|28|97|3
14|3|Contradictory|55|47|71|47|73|46|100|5";
    public static readonly DriverProfile[] All=Load();
    private static DriverProfile[] Load()
    {
      var list=new List<DriverProfile>();
      var seen=new HashSet<string>(StringComparer.Ordinal);
      var counts=new int[FamilyNames.Length];
      foreach(string row in ProfileData.Split(new char[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries))
      {
        string[] x=row.Split('|');
        if(x.Length!=11)throw new InvalidOperationException("Malformed profile: "+row);
        int family=int.Parse(x[0],CultureInfo.InvariantCulture),variant=int.Parse(x[1],CultureInfo.InvariantCulture);
        if(family<0||family>=15||variant<0||variant>=4)throw new InvalidOperationException("Invalid family/variant");
        if(!seen.Add(x[2]))throw new InvalidOperationException("Duplicate profile: "+x[2]);
        counts[family]++;
        int id=list.Count;
        list.Add(new DriverProfile(id,family,variant,x[2],
          int.Parse(x[3]),int.Parse(x[4]),int.Parse(x[5]),
          int.Parse(x[6]),int.Parse(x[7]),int.Parse(x[8]),
          int.Parse(x[9]),int.Parse(x[10])));
      }
      if(list.Count!=60)throw new InvalidOperationException("Expected 60 distinct personalities");
      foreach(int c in counts)if(c!=4)throw new InvalidOperationException("Expected 4 per family");
      return list.ToArray();
    }
    public static DriverProfile Choose(Random rng,int vehicleClass,int trafficMode)
    {
      // Family distribution is influenced by traffic mode, but all 60 remain reachable.
      int selected=rng.Next(60);
      if(trafficMode==0 && rng.Next(100)<55)selected=rng.Next(4)*4 + rng.Next(4);
      if(trafficMode==2 && rng.Next(100)<45)selected=(1+rng.Next(4))*4 + rng.Next(4);
      // Larger vehicles are more likely to get a plausible professional driver.
      if((vehicleClass==10 || vehicleClass==11 || vehicleClass==17 || vehicleClass==20) && rng.Next(100)<75)
        selected=(rng.Next(2)==0?5:6)*4+rng.Next(4);
      return All[selected];
    }
  }

  public sealed class TrafficSignals
  {
    public bool Jam, Blocked, Tailgated, PlayerHonk, OtherHonk, NearCrash, Rain,
      Night, Siren, OtherDriver, FastRoad, AtTrafficSignal, SuddenBrake;
    public float CurrentSpeed, TargetSpeed, DistanceAhead, DistanceBehind;
    public int NearbyCars;
  }

  public sealed class DriverMemory
  {
    public DriverProfile Profile;
    public float Mood, Stress, Resentment;
    public int LastDecision, LastEvent, LastHorn, LastRoadblock, StoppedSince;
    public DriverAction LastAction;
    public int Decisions, Interactions;
  }

  public sealed class Decision
  {
    public DriverAction Action;
    public TrafficEvent Event;
    public float CruiseSpeed;
    public int DrivingFlags;
    public int HornMilliseconds;
    public int TempActionId;
    public int TempActionMs;
    public string Reason;
  }

  public enum AutonomousScene
  {
    None=0, HornExchange=1, Hesitation=2, QuickDeparture=3,
    CourtesySignals=4, ImpatientFlashes=5, CautiousPulse=6
  }

  // Gameplay-only simulation policy: this never operates a real vehicle.
  // It deliberately selects actions without needing player input or a crash.
  public static class AutonomousTrafficPolicy
  {
    public static int IntervalMs(TrafficMode mode)
    {
      return mode==TrafficMode.Realistic?8500:
          mode==TrafficMode.Balanced?3200:1850;
    }

    public static int CooldownMs(TrafficMode mode)
    {
      return mode==TrafficMode.Realistic?23000:
          mode==TrafficMode.Balanced?12500:7500;
    }

    public static AutonomousScene Select(DriverProfile p,TrafficMode mode,
      float speed,float distanceAhead,float distanceBehind,
      bool trafficLight,bool raining,int roll)
    {
      if(p==null)throw new ArgumentNullException("profile");
      if(speed<0f || speed>45f || roll<0 || roll>99)
        return AutonomousScene.None;
      // Avoid random strong driving manoeuvres at traffic lights.
      bool nearQueue=distanceAhead<17f || speed<3.5f;
      bool clearRoad=distanceAhead>24f && distanceBehind>17f &&
        speed>5f && speed<25f && !trafficLight && !raining;
      int aggression=p.Aggression+p.Unpredictability/3;
      int patience=p.Patience+p.Law/3;
      if(trafficLight || nearQueue)
      {
        if(patience>115)
          return roll<60?AutonomousScene.CourtesySignals:
            AutonomousScene.CautiousPulse;
        if(aggression>80)
          return roll<70?AutonomousScene.HornExchange:
            AutonomousScene.ImpatientFlashes;
        return roll<52?AutonomousScene.HornExchange:
          AutonomousScene.CourtesySignals;
      }
      if(clearRoad && p.Pace>8 && (p.Aggression>40 || p.Family==7))
        return roll<78?AutonomousScene.QuickDeparture:
          AutonomousScene.ImpatientFlashes;
      if(clearRoad && p.Focus<55)
        return roll<55?AutonomousScene.Hesitation:
          AutonomousScene.CourtesySignals;
      if(clearRoad && aggression>70 && mode==TrafficMode.Chaos)
        return roll<68?AutonomousScene.QuickDeparture:
          AutonomousScene.HornExchange;
      if(clearRoad && p.Patience<35)
        return roll<60?AutonomousScene.Hesitation:
          AutonomousScene.ImpatientFlashes;
      if(mode==TrafficMode.Realistic)
        return roll<70?AutonomousScene.CourtesySignals:
          AutonomousScene.CautiousPulse;
      if(mode==TrafficMode.Chaos && roll<24)
        return AutonomousScene.ImpatientFlashes;
      return roll<48?AutonomousScene.CourtesySignals:
          roll<76?AutonomousScene.HornExchange:
          AutonomousScene.CautiousPulse;
    }

    public static bool MayBrake(float speed,float ahead,float behind,
      bool light,bool rain)
    {
      return !light && !rain && speed>5f && speed<18f &&
        ahead>22f && behind>18f;
    }

    public static bool MayAccelerate(float speed,float ahead,
      bool light,bool rain)
    {
      return !light && !rain && speed>3f && speed<23f && ahead>28f;
    }

    public static bool ShouldSelect(float distanceFromPlayer,
      bool missionVehicle,bool emergencyVehicle,bool driverPresent,
      int now,int lastAutonomousAt,TrafficMode mode)
    {
      return driverPresent && !missionVehicle && !emergencyVehicle &&
         distanceFromPlayer>=10f && distanceFromPlayer<=82f &&
         now-lastAutonomousAt>=CooldownMs(mode);
    }
  }

  // Pure and deterministic control policy, separately unit-tested from GTA.
  // It decides which NPCs are safe to actively control with native wander tasks,
  // so not every ambient driver abruptly changes their path.
  public static class VisibleDrivingPolicy
  {
    public static int ControlChance(DriverProfile profile,TrafficMode mode,int requestedChance)
    {
      if(profile==null)throw new ArgumentNullException("profile");
      int baseChance=Math.Max(0,Math.Min(100,requestedChance));
      if(mode==TrafficMode.Realistic)baseChance=(int)(baseChance*0.48f);
      else if(mode==TrafficMode.Chaos)baseChance=Math.Min(100,baseChance+21);
      int personality=(profile.Aggression+profile.Unpredictability)/2;
      int adjustment=(personality-50)/6;
      if(profile.Family==5||profile.Family==6)adjustment-=6;
      return Math.Max(0,Math.Min(100,baseChance+adjustment));
    }

    public static bool ShouldControl(DriverProfile profile,TrafficMode mode,
      int requestedChance,bool atTrafficLights,float distanceAhead,
      float currentSpeed,float playerDistance,float reactionRadius,
      int activeControllers,int maximumControllers,int roll)
    {
      if(profile==null || atTrafficLights ||
         currentSpeed<1.2f || distanceAhead<9f ||
         playerDistance>reactionRadius ||
         activeControllers>=maximumControllers)return false;
      return roll<ControlChance(profile,mode,requestedChance);
    }

    public static bool HasNoticeableResponse(TrafficEvent e,DriverAction action)
    {
      if(e==TrafficEvent.PlayerHorn || e==TrafficEvent.OtherHorn ||
         e==TrafficEvent.BlockedAhead || e==TrafficEvent.Congestion ||
         e==TrafficEvent.Tailgated || e==TrafficEvent.NearCollision)return true;
      return action==DriverAction.Detour || action==DriverAction.Hesitate ||
             action==DriverAction.Challenge || action==DriverAction.Panic;
    }
  }

  public static class TrafficBrain
  {
    public static TrafficEvent Sense(TrafficSignals s,DriverMemory m,Random rng)
    {
      if(s.NearCrash)return TrafficEvent.NearCollision;
      if(s.Siren)return TrafficEvent.SirenNearby;
      if(s.PlayerHonk)return TrafficEvent.PlayerHorn;
      if(s.OtherHonk)return TrafficEvent.OtherHorn;
      if(s.Blocked)return TrafficEvent.BlockedAhead;
      if(s.Jam)return TrafficEvent.Congestion;
      if(s.Tailgated)return TrafficEvent.Tailgated;
      if(s.SuddenBrake)return TrafficEvent.SuddenBraking;
      if(s.AtTrafficSignal && rng.Next(100)<60)return TrafficEvent.TrafficSignal;
      if(s.Rain && rng.Next(100)<55)return TrafficEvent.WetRoad;
      if(s.Night && rng.Next(100)<35)return TrafficEvent.NightTime;
      if(s.OtherDriver && rng.Next(100)<35)return TrafficEvent.SocialInteraction;
      if(s.FastRoad)return TrafficEvent.HighSpeedRoad;
      return TrafficEvent.FreeFlow;
    }

    public static Decision Think(DriverMemory memory,TrafficEvent e,TrafficSignals s,
      TrafficMode mode,Random random,int now)
    {
      DriverProfile p=memory.Profile;
      if(p==null)throw new ArgumentNullException("Profile");
      float severity=mode==TrafficMode.Realistic?0.70f:mode==TrafficMode.Balanced?1.0f:1.4f;
      int roll=random.Next(100);
      float frustration=(100-p.Patience)*0.40f + p.Aggression*0.36f +
                        memory.Stress*0.32f + memory.Resentment*0.15f;
      float chaos=p.Unpredictability*severity;
      memory.Stress=Clamp(memory.Stress-2.5f,0f,100f);
      memory.Resentment=Clamp(memory.Resentment-1.0f,0f,100f);
      if(e==TrafficEvent.Congestion||e==TrafficEvent.BlockedAhead) {
        memory.Stress=Clamp(memory.Stress+(100-p.Patience)*0.12f*severity,0,100);
      }
      if(e==TrafficEvent.PlayerHorn||e==TrafficEvent.OtherHorn||e==TrafficEvent.Tailgated) {
        memory.Resentment=Clamp(memory.Resentment+(p.Aggression/6f)*severity,0,100);
        memory.Stress=Clamp(memory.Stress+6f*severity,0,100);
      }
      if(e==TrafficEvent.NearCollision||e==TrafficEvent.SuddenBraking)
        memory.Stress=Clamp(memory.Stress+(100-p.Skill)*0.18f+10,0,100);
      memory.Mood=Clamp(memory.Mood + (p.Patience-50)*0.008f - memory.Stress*0.018f,-100,100);

      var d=new Decision();
      d.Action=DriverAction.Cruise;d.Event=e;
      d.Reason=ProfileCatalog.FamilyNames[p.Family]+":"+e.ToString();
      float baseSpeed=12.0f+p.Pace*0.16f+(p.Skill-50)*0.055f;
      if(mode==TrafficMode.Chaos)baseSpeed*=1.20f;
      if(mode==TrafficMode.Realistic)baseSpeed*=0.93f;
      d.CruiseSpeed=Clamp(baseSpeed,6f,36f);
      // GTA V style presets: 786603 Normal, 262275 Strict, 1074528293 Rushed, 786468 AvoidTraffic.
      // Values cross-checked against SHVDN DrivingStyle and GTA vehicle driving flags.
      int normalStyle=786603;
      int carefulStyle=262275;
      int hurriedStyle=1074528293;
      int riskyStyle=786468;
      d.DrivingFlags=p.Law>70?carefulStyle:normalStyle;
      if(p.Aggression>68 && p.Law<45)d.DrivingFlags=hurriedStyle;
      if(p.Law<20 && mode==TrafficMode.Chaos)d.DrivingFlags=riskyStyle;
      if(e==TrafficEvent.WetRoad||e==TrafficEvent.NightTime) {
        d.CruiseSpeed*=p.Law>45?0.78f:0.91f;
        if(p.Family==13 && p.Variant<2)d.CruiseSpeed*=0.72f;
      }
      if(e==TrafficEvent.SirenNearby) {
        d.Action=p.Law>35?DriverAction.Yield:DriverAction.Avoid;
        d.CruiseSpeed*=0.72f;
      }
      else if(e==TrafficEvent.NearCollision) {
        d.Action=p.Focus>55?DriverAction.Brake:DriverAction.Panic;
        d.CruiseSpeed*=0.56f;
      }
      else if(e==TrafficEvent.BlockedAhead||e==TrafficEvent.Congestion) {
        if(frustration*severity>65f && roll < 35+(int)(chaos*0.3f))
          d.Action=p.Skill>58?DriverAction.Detour:DriverAction.Horn;
        else if(p.Patience>70)d.Action=DriverAction.Wait;
        else if(p.Family==4 || p.Family==9)d.Action=DriverAction.Hesitate;
        else d.Action=DriverAction.Horn;
        d.CruiseSpeed*=0.62f;
      }
      else if(e==TrafficEvent.PlayerHorn||e==TrafficEvent.OtherHorn) {
        if(p.Aggression*severity>69f && roll<62)d.Action=DriverAction.Challenge;
        else if(p.Patience>70)d.Action=DriverAction.Yield;
        else if(p.Family==9)d.Action=DriverAction.Panic;
        else d.Action=DriverAction.Horn;
      }
      else if(e==TrafficEvent.Tailgated) {
        if(p.Aggression>65 && roll<68)d.Action=DriverAction.Challenge;
        else if(p.Patience>50)d.Action=DriverAction.Yield;
        else d.Action=DriverAction.Accelerate;
      }
      else if(e==TrafficEvent.SuddenBraking||e==TrafficEvent.TrafficSignal) {
        d.Action=p.Focus<45?DriverAction.Panic:DriverAction.SlowDown;
      }
      else if(e==TrafficEvent.SocialInteraction) {
        d.Action=p.Social>70?DriverAction.Yield: p.Aggression>65?DriverAction.Horn:DriverAction.Cruise;
      }
      else if(e==TrafficEvent.HighSpeedRoad) {
        d.Action=p.Pace>17?DriverAction.Accelerate:DriverAction.Cruise;
      }

      // Every family changes an observable policy, rather than only a display label.
      switch(p.Family) {
        case 0: d.DrivingFlags=carefulStyle; if(e==TrafficEvent.FreeFlow)d.Action=DriverAction.Cruise;break;
        case 1: if(e==TrafficEvent.Tailgated || e==TrafficEvent.PlayerHorn) d.Action=DriverAction.Challenge;break;
        case 2: if(e==TrafficEvent.Congestion || e==TrafficEvent.BlockedAhead)d.Action=DriverAction.Horn;break;
        case 3: if(e==TrafficEvent.HighSpeedRoad || e==TrafficEvent.FreeFlow) d.Action=DriverAction.Accelerate;break;
        case 4:
          if(e==TrafficEvent.FreeFlow && roll<20+(int)(chaos*0.32f))d.Action=DriverAction.Hesitate;
          if(p.Variant==3 && (e==TrafficEvent.Congestion||e==TrafficEvent.TrafficSignal))d.Action=DriverAction.Brake;
          break;
        case 5: d.CruiseSpeed*=0.78f;d.DrivingFlags=p.Variant==1?normalStyle:carefulStyle;break;
        case 6: if(p.Variant==1||p.Variant==2){d.CruiseSpeed*=0.84f;d.DrivingFlags=carefulStyle;}break;
        case 7: if(p.Variant==1)d.CruiseSpeed*=0.83f; else if(e==TrafficEvent.HighSpeedRoad)d.Action=DriverAction.Accelerate;break;
        case 8: if(e==TrafficEvent.Congestion && p.Skill>65)d.Action=DriverAction.Detour;break;
        case 9: if(e==TrafficEvent.NearCollision || e==TrafficEvent.PlayerHorn)d.Action=DriverAction.Panic;break;
        case 10: if(e==TrafficEvent.SocialInteraction || e==TrafficEvent.Tailgated)d.Action=p.Variant==3?DriverAction.Horn:DriverAction.Yield;break;
        case 11: if(e==TrafficEvent.FreeFlow && roll<((100-p.Focus)*0.5f))d.Action=DriverAction.Hesitate;break;
        case 12: d.DrivingFlags=p.Variant==0?carefulStyle:p.Variant==2?riskyStyle:normalStyle;break;
        case 13:
          if((e==TrafficEvent.WetRoad && p.Variant==0)||(e==TrafficEvent.NightTime && p.Variant==1))
            d.Action=DriverAction.SlowDown;
          if(e==TrafficEvent.Congestion && p.Variant>=2)d.Action=DriverAction.Horn;
          break;
        case 14: if(roll<chaos*0.30f)d.Action=(DriverAction)(1+random.Next(11));break;
      }

      // The 4 variants in each family have independent traits & signature rules.
      if(p.Variant==0 && d.Action==DriverAction.Horn && p.Patience>65)d.Action=DriverAction.SlowDown;
      if(p.Variant==1 && d.Action==DriverAction.Cruise && p.Pace>15)d.Action=DriverAction.Accelerate;
      if(p.Variant==2 && d.Action==DriverAction.Yield && p.Aggression>55)d.Action=DriverAction.Horn;
      if(p.Variant==3 && (d.Action==DriverAction.Hesitate||d.Action==DriverAction.Panic))
        d.CruiseSpeed*=0.72f;

      switch(d.Action) {
        case DriverAction.Yield: d.CruiseSpeed*=0.76f;break;
        case DriverAction.Wait: d.CruiseSpeed*=0.70f;break;
        case DriverAction.SlowDown: d.CruiseSpeed*=0.79f;break;
        case DriverAction.Brake: d.CruiseSpeed*=0.58f;break;
        case DriverAction.Panic: d.CruiseSpeed*=0.66f;break;
        case DriverAction.Accelerate: d.CruiseSpeed*=1.20f;break;
        case DriverAction.Challenge: d.CruiseSpeed*=1.12f;break;
        case DriverAction.Hesitate: d.CruiseSpeed*=0.80f;break;
        case DriverAction.Detour: d.DrivingFlags=hurriedStyle;break;
        case DriverAction.Horn: d.HornMilliseconds=300+random.Next(400);break;
      }
      if(d.Action==DriverAction.Challenge && random.Next(100)<40)
        d.HornMilliseconds=240+random.Next(300);
      if(d.Action==DriverAction.Brake && random.Next(100)<55) {
        d.TempActionId=24;d.TempActionMs=450+random.Next(250);
      }
      if(d.Action==DriverAction.Hesitate && random.Next(100)<40) {
        d.TempActionId=6;d.TempActionMs=300+random.Next(220);
      }
      // The mod deliberately avoids ramming, forced collisions and mission vehicles.
      d.CruiseSpeed=Clamp(d.CruiseSpeed,4f,mode==TrafficMode.Chaos?35f:30f);
      memory.LastDecision=now;
      memory.LastEvent=(int)e;memory.LastAction=d.Action;memory.Decisions++;
      if(e!=TrafficEvent.FreeFlow)memory.Interactions++;
      return d;
    }

    private static float Clamp(float value,float min,float max)
    {return Math.Max(min,Math.Min(max,value));}
  }
}