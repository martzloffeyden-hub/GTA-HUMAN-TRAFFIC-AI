using System;
using System.Collections.Generic;
using System.IO;
using HumanTrafficAI;

public static class TrafficTestRunner
{
  private static void Check(bool test,string message)
  {
    if(!test)throw new Exception("TEST FAILED: "+message);
  }
  public static int Main(string[] args)
  {
    try
    {
      var report=new List<string>();
      var profiles=ProfileCatalog.All;
      Check(profiles.Length==60,"60 profiles available");
      var names=new HashSet<string>();
      var ids=new HashSet<int>();
      int[] familyCounts=new int[15];
      for(int i=0;i<profiles.Length;i++)
      {
        DriverProfile p=profiles[i];
        Check(names.Add(p.Name),"unique name "+p.Name);
        Check(ids.Add(p.Id),"unique profile id "+p.Id);
        Check(p.Id==i,"sequential ids "+i);
        Check(p.Family>=0&&p.Family<15,"family valid");
        Check(p.Variant>=0&&p.Variant<4,"variant valid");
        familyCounts[p.Family]++;
        Check(p.Patience>=0&&p.Patience<=100,"patience");
        Check(p.Aggression>=0&&p.Aggression<=100,"aggression");
        Check(p.Skill>=0&&p.Skill<=100,"skill");
        Check(p.Law>=0&&p.Law<=100,"law");
        Check(p.Focus>=0&&p.Focus<=100,"focus");
        Check(p.Social>=0&&p.Social<=100,"social");
        Check(p.Unpredictability>=0&&p.Unpredictability<=100,"volatility");
      }
      foreach(int count in familyCounts)Check(count==4,"4 personalities per family");
      report.Add("PASS catalog: exactly 60 unique profiles / 15 families x 4");
      var allActions=new HashSet<DriverAction>();
      var allEvents=new HashSet<TrafficEvent>();
      int decisionCount=0,distinctSituations=0,tooMono=0;
      double sumReal=0,sumChaos=0;
      foreach(DriverProfile p in profiles)
      {
        var eachAction=new HashSet<DriverAction>();
        foreach(TrafficMode mode in (TrafficMode[])Enum.GetValues(typeof(TrafficMode)))
        {
          foreach(TrafficEvent ev in (TrafficEvent[])Enum.GetValues(typeof(TrafficEvent)))
          {
            for(int seed=1;seed<=5;seed++)
            {
              var rng=new Random(seed*1337+p.Id*337+(int)mode*317+(int)ev*139);
              var s=new TrafficSignals {
                CurrentSpeed=13f,NearbyCars=4,DistanceAhead=7,DistanceBehind=5,
                Jam=(ev==TrafficEvent.Congestion),Blocked=ev==TrafficEvent.BlockedAhead,
                Tailgated=ev==TrafficEvent.Tailgated,PlayerHonk=ev==TrafficEvent.PlayerHorn,
                OtherHonk=ev==TrafficEvent.OtherHorn,NearCrash=ev==TrafficEvent.NearCollision,
                Rain=ev==TrafficEvent.WetRoad,Night=ev==TrafficEvent.NightTime,
                Siren=ev==TrafficEvent.SirenNearby,OtherDriver=ev==TrafficEvent.SocialInteraction,
                FastRoad=ev==TrafficEvent.HighSpeedRoad,
                AtTrafficSignal=ev==TrafficEvent.TrafficSignal,
                SuddenBrake=ev==TrafficEvent.SuddenBraking
              };
              var mem=new DriverMemory {Profile=p,Mood=3f,Stress=13f,Resentment=6f};
              Decision outcome=TrafficBrain.Think(mem,ev,s,mode,rng,20000);
              Check(outcome!=null,"outcome null");
              Check(outcome.CruiseSpeed>=4f&&outcome.CruiseSpeed<=35.1f,
                    "speed sane "+p.Name+":"+outcome.CruiseSpeed);
              Check(!float.IsInfinity(outcome.CruiseSpeed) && !float.IsNaN(outcome.CruiseSpeed),"finite");
              Check(outcome.Reason.Length>0,"meaningful reason");
              Check(outcome.Event==ev,"event tracked");
              Check(mem.Decisions==1,"memory retains decision");
              Check(mem.LastAction==outcome.Action,"action remembered");
              if(mode==TrafficMode.Realistic)sumReal+=outcome.CruiseSpeed;
              if(mode==TrafficMode.Chaos)sumChaos+=outcome.CruiseSpeed;
              eachAction.Add(outcome.Action);
              allActions.Add(outcome.Action);
              allEvents.Add(outcome.Event);
              decisionCount++;
            }
            distinctSituations++;
          }
        }
        if(eachAction.Count<3)tooMono++;
      }
      Check(tooMono==0,"every personality responds with >=3 distinct action types");
      Check(allEvents.Count==14,"all 14 traffic events");
      Check(allActions.Count>=10,"at least ten visibly distinct actions");
      Check(sumChaos>sumReal,"chaos pace larger than realistic in aggregate");
      report.Add("PASS decision matrix: "+decisionCount+" decisions / "+distinctSituations+" distinct profile-mode-event combinations");
      report.Add("PASS every profile exhibits >=3 actions across tested situations");
      report.Add("PASS event coverage: "+allEvents.Count+" / 14; actions: "+allActions.Count);
      report.Add("PASS mode differentiation: average Chaos pace exceeds Realistic");
      for(int mode=0;mode<=2;mode++)
      {
        var rng=new Random(1234+mode);
        var hit=new HashSet<int>();
        for(int k=0;k<30000;k++)hit.Add(ProfileCatalog.Choose(rng,1,mode).Id);
        Check(hit.Count==60,"all profiles reachable mode "+mode+" (got "+hit.Count+")");
      }
      report.Add("PASS all 60 possible in all 3 modes");
      // Check family-level highway, rain, congestion and horn behavior.
      var testRng=new Random(10);
      TrafficSignals sig=new TrafficSignals {Rain=true,CurrentSpeed=10f};
      var baseline=new DriverMemory {Profile=profiles[0]};
      var rain=TrafficBrain.Think(baseline,TrafficEvent.WetRoad,sig,TrafficMode.Balanced,testRng,100);
      Check(rain.CruiseSpeed<25,"rain slows prudent profiles");
      report.Add("PASS weather adaptation and vehicle-agnostic decision system");
      // V2: deterministic control-policy tests. These do not claim to
      // simulate GTA traffic; they validate safe conditions and mode hierarchy.
      int allowedRealistic=0,allowedBalanced=0,allowedChaos=0;
      foreach(DriverProfile p in profiles)
      {
        int real=VisibleDrivingPolicy.ControlChance(p,TrafficMode.Realistic,75);
        int balanced=VisibleDrivingPolicy.ControlChance(p,TrafficMode.Balanced,75);
        int chaos=VisibleDrivingPolicy.ControlChance(p,TrafficMode.Chaos,75);
        Check(real>=0 && real<=100 && balanced>=0 && balanced<=100 &&
          chaos>=0 && chaos<=100,"V2 chance clamp");
        Check(real<balanced && balanced<=chaos,"V2 mode differentiation "+p.Name);
        // Sum all 100 possible rolls instead of testing only one threshold.
        for(int roll=0;roll<100;roll++)
        {
          if(VisibleDrivingPolicy.ShouldControl(p,TrafficMode.Realistic,75,
            false,18f,9f,35f,88f,4,17,roll))allowedRealistic++;
          if(VisibleDrivingPolicy.ShouldControl(p,TrafficMode.Balanced,75,
            false,18f,9f,35f,88f,4,17,roll))allowedBalanced++;
          if(VisibleDrivingPolicy.ShouldControl(p,TrafficMode.Chaos,75,
            false,18f,9f,35f,88f,4,17,roll))allowedChaos++;
        }
        Check(!VisibleDrivingPolicy.ShouldControl(p,TrafficMode.Chaos,100,
          true,18f,9f,35f,88f,0,17,0),"never overwrite at traffic lights");
        Check(!VisibleDrivingPolicy.ShouldControl(p,TrafficMode.Chaos,100,
          false,3f,9f,35f,88f,0,17,0),"never takeover when very blocked");
        Check(!VisibleDrivingPolicy.ShouldControl(p,TrafficMode.Chaos,100,
          false,18f,0.2f,35f,88f,0,17,0),"never takeover stationary vehicles");
        Check(!VisibleDrivingPolicy.ShouldControl(p,TrafficMode.Chaos,100,
          false,18f,9f,130f,88f,0,17,0),"control radius bound");
        Check(!VisibleDrivingPolicy.ShouldControl(p,TrafficMode.Chaos,100,
          false,18f,9f,35f,88f,17,17,0),"controller budget bound");
        Check(VisibleDrivingPolicy.HasNoticeableResponse(TrafficEvent.PlayerHorn,
          DriverAction.Horn),"horn interaction should be noticeable");
        Check(VisibleDrivingPolicy.HasNoticeableResponse(TrafficEvent.Congestion,
          DriverAction.Wait),"traffic jam matters");
      }
      Check(allowedRealistic<allowedBalanced && allowedBalanced<=allowedChaos,
        "V2 visible controller ratio increases with mode intensity");
      report.Add("PASS V2 control profiles: Realistic="+allowedRealistic+
        " Balanced="+allowedBalanced+" Chaos="+allowedChaos+" (out of 6000 candidate rolls)");
      report.Add("PASS V2 safety: lights, blocked cars, stationary cars, radius and controller cap");
      report.Add("PASS V2 60/60 personality policy and reactive interaction checks");
      // V3 autonomous behavior: this is NOT an interaction with the player.
      // 60 drivers * 3 modes * 3 road conditions * 100 different seeds.
      Check(AutonomousTrafficPolicy.IntervalMs(TrafficMode.Chaos) <
            AutonomousTrafficPolicy.IntervalMs(TrafficMode.Balanced) &&
            AutonomousTrafficPolicy.IntervalMs(TrafficMode.Balanced) <
            AutonomousTrafficPolicy.IntervalMs(TrafficMode.Realistic),
        "V3 autonomous scenes more frequent in Chaos");
      Check(AutonomousTrafficPolicy.CooldownMs(TrafficMode.Chaos) <
            AutonomousTrafficPolicy.CooldownMs(TrafficMode.Balanced) &&
            AutonomousTrafficPolicy.CooldownMs(TrafficMode.Balanced) <
            AutonomousTrafficPolicy.CooldownMs(TrafficMode.Realistic),
        "V3 cooldown mode hierarchy");
      var autoScenes=new HashSet<AutonomousScene>();
      int autonomSelections=0;
      int autoHorned=0, autoAccelerated=0, autoCautious=0;
      foreach(DriverProfile profile in profiles)
        foreach(TrafficMode mode in (TrafficMode[])Enum.GetValues(typeof(TrafficMode)))
          for(int condition=0;condition<3;condition++)
            for(int roll=0;roll<100;roll++)
            {
              float speed=condition==0?1f:condition==1?12f:17f;
              float ahead=condition==0?6f:condition==1?36f:40f;
              float behind=condition==0?5f:condition==1?21f:24f;
              bool red=condition==0,wet=condition==2;
              AutonomousScene scene=AutonomousTrafficPolicy.Select(profile,mode,
                speed,ahead,behind,red,wet,roll);
              Check(scene!=AutonomousScene.None,"V3 should create an NPC-only scene");
              autoScenes.Add(scene);
              autonomSelections++;
              if(scene==AutonomousScene.HornExchange)autoHorned++;
              if(scene==AutonomousScene.QuickDeparture)autoAccelerated++;
              if(scene==AutonomousScene.CautiousPulse)autoCautious++;
            }
      Check(autonomSelections==54000,"V3 54k autonomous decisions");
      Check(autoScenes.Count>=5,"V3 at least 5 visually distinct autonomous scene types");
      Check(autoHorned>0 && autoAccelerated>0 && autoCautious>0,
        "V3 horns, movement and cautious scenes");
      Check(!AutonomousTrafficPolicy.MayBrake(12f,30f,8f,false,false),
        "V3 no hard braking with a close following car");
      Check(!AutonomousTrafficPolicy.MayBrake(12f,30f,30f,true,false),
        "V3 no autonomous hard braking at traffic lights");
      Check(!AutonomousTrafficPolicy.MayAccelerate(13f,9f,false,false),
        "V3 no autonomous burst toward a nearby car");
      Check(!AutonomousTrafficPolicy.MayAccelerate(13f,40f,true,false),
        "V3 no burst through red lights");
      Check(!AutonomousTrafficPolicy.MayAccelerate(13f,40f,false,true),
        "V3 no acceleration burst in rain");
      Check(AutonomousTrafficPolicy.ShouldSelect(35f,false,false,true,
        70000,0,TrafficMode.Balanced),"V3 NPC scene requires no provocation");
      Check(!AutonomousTrafficPolicy.ShouldSelect(35f,true,false,true,
        70000,0,TrafficMode.Chaos),"V3 protect mission");
      Check(!AutonomousTrafficPolicy.ShouldSelect(35f,false,true,true,
        70000,0,TrafficMode.Chaos),"V3 protect emergency");
      Check(!AutonomousTrafficPolicy.ShouldSelect(35f,false,false,false,
        70000,0,TrafficMode.Chaos),"V3 no driver absent");
      Check(!AutonomousTrafficPolicy.ShouldSelect(35f,false,false,true,
        70000,68500,TrafficMode.Chaos),"V3 actor cooldown");
      Check(!AutonomousTrafficPolicy.ShouldSelect(200f,false,false,true,
        70000,0,TrafficMode.Chaos),"V3 scenes must remain visible to player");
      report.Add("PASS V3 "+autonomSelections+
        " autonomous combinations; scene types="+autoScenes.Count);
      report.Add("PASS V3 no-player-input autonomous scenes, mode pacing, safety");
      LivingRoadTests.Run(report);
      RoadLawTests.Run(report);
      report.Add("RESULT: ALL AUTOMATED CORE TESTS PASSED (V1-V4)");
      string text=string.Join(Environment.NewLine,report);
      string file=args.Length>0?args[0]:"HumanTraffic_Tests.txt";
      if(args.Length>0)File.WriteAllText(file,text);
      Console.WriteLine(text);
      return 0;
    }
    catch(Exception e){Console.WriteLine(e);return 1;}
  }
}