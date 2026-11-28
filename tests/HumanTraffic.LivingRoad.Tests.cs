// HumanTrafficAI V4 - broad pure-policy matrix with no game runtime required.
using System;
using System.Collections.Generic;
using HumanTrafficAI;
public static class LivingRoadTests
{
  private static int checks;
  private static void Check(bool value,string description)
  {
    if(!value)throw new Exception("V4 POLICY FAIL: "+description);
    checks++;
  }
  public static int Run(List<string> report)
  {
    checks=0;
    Check(LivingRoadPolicy.DecisionBudget(0,5)==0,"no actors, no decisions");
    Check(LivingRoadPolicy.DecisionBudget(1,5)==1,"tiny population");
    Check(LivingRoadPolicy.DecisionBudget(8,5)==2,"sparse population");
    Check(LivingRoadPolicy.DecisionBudget(17,5)==3,"medium population");
    Check(LivingRoadPolicy.DecisionBudget(46,5)==5,"full population");
    Check(LivingRoadPolicy.DecisionBudget(46,12)==6,"work budget ceiling");
    Check(LivingRoadPolicy.FpsBudget(5,15f)==1,"very low FPS safety");
    Check(LivingRoadPolicy.FpsBudget(5,25f)==2,"medium low FPS safety");
    Check(LivingRoadPolicy.FpsBudget(5,35f)==3,"moderate FPS budget");
    Check(LivingRoadPolicy.FpsBudget(5,58f)==5,"normal FPS full quality");
    Check(LivingRoadPolicy.FpsBudget(0,20f)==0,"no actors stay idle");
    Check(LivingRoadPolicy.FpsBudget(4,float.NaN)==4,"invalid FPS fallback");
    Check(LivingRoadPolicy.FpsScanDelay(1200,18f)==2800,"low FPS slow scans");
    Check(LivingRoadPolicy.FpsScanDelay(1200,28f)==1900,"medium FPS slow scans");
    Check(LivingRoadPolicy.FpsScanDelay(1200,58f)==1200,"normal FPS normal scans");
    Check(LivingRoadPolicy.FpsScanDelay(1200,float.NaN)==1200,"bad FPS normal scans");
    Check(LivingRoadPolicy.ScanDelay(1200,0)==900,"sparse scan faster");
    Check(LivingRoadPolicy.ScanDelay(1200,50)==1500,"dense scan slower");
    Check(LivingRoadPolicy.ScanDelay(1200,20)==1200,"normal scan");
    Check(LivingRoadPolicy.SceneDelay(TrafficMode.Realistic,0)>
      LivingRoadPolicy.SceneDelay(TrafficMode.Realistic,20),"no candidate backoff");
    Check(LivingRoadPolicy.SceneDelay(TrafficMode.Chaos,2)>
      LivingRoadPolicy.SceneDelay(TrafficMode.Chaos,12),"low density backoff");
    Check(LivingRoadPolicy.SmoothTarget(0f,20f,4f)==20f,"first target");
    Check(LivingRoadPolicy.SmoothTarget(12f,24f,4f)==16f,"smooth accelerate");
    Check(LivingRoadPolicy.SmoothTarget(21f,5f,4f)==17f,"smooth decelerate");
    Check(LivingRoadPolicy.HeadingChange(359f,1f)==2f,"angle forward wrap");
    Check(LivingRoadPolicy.HeadingChange(1f,359f)==-2f,"angle reverse wrap");
    Check(LivingRoadPolicy.TurnIndicator(15f,9f,5000,false,false),"natural turn");
    Check(!LivingRoadPolicy.TurnIndicator(3f,9f,5000,false,false),"minor correction");
    Check(!LivingRoadPolicy.TurnIndicator(70f,9f,5000,false,false),"U-turn");
    Check(!LivingRoadPolicy.TurnIndicator(15f,9f,1000,false,false),"turn cooldown");
    Check(!LivingRoadPolicy.TurnIndicator(15f,9f,5000,true,false),"signal busy");
    Check(!LivingRoadPolicy.TurnIndicator(15f,9f,5000,false,true),"traffic light stop");
    Check(!LivingRoadPolicy.TurnIndicator(15f,25f,5000,false,false),"no high speed turn signal");
    Check(LivingRoadPolicy.IsMissionProtected(false,false,false,true),"ambient eligible");
    Check(!LivingRoadPolicy.IsMissionProtected(true,false,false,true),"mission excluded");
    Check(!LivingRoadPolicy.IsMissionProtected(false,true,false,true),"emergency excluded");
    Check(!LivingRoadPolicy.IsMissionProtected(false,false,true,true),"player excluded");
    Check(!LivingRoadPolicy.IsMissionProtected(false,false,false,false),"disabled");
    var s=new TrafficSignals {CurrentSpeed=12f,DistanceAhead=80f,
      DistanceBehind=40f};
    foreach(TrafficMode mode in (TrafficMode[])Enum.GetValues(typeof(TrafficMode)))
    {
      foreach(DriverProfile profile in ProfileCatalog.All)
      {
        for(int kind=0;kind<9;kind++)
        {
          s.DistanceAhead=kind==0?2:kind==1?8:kind==2?14:kind==3?22:90;
          s.NearCrash=kind==4;
          s.Siren=kind==5;
          s.Rain=kind==6;
          s.Night=kind==7;
          s.Jam=kind==8;
          s.AtTrafficSignal=kind==8;
          float target=LivingRoadPolicy.ContextSpeed(profile,s,mode,28f);
          Check(!float.IsNaN(target)&&!float.IsInfinity(target),
            "finite profile speed "+profile.Id+"/"+kind);
          Check(target>=2.8f && target<=34f,"bounded profile speed");
          if(s.DistanceAhead<6f)Check(target<=3.01f,"close vehicle reduces speed");
          if(s.NearCrash)Check(target<=5.01f,"near collision response");
          if(s.Siren)Check(target<=9.01f,"emergency yielding speed");
          if(s.Jam)Check(target<=8.01f,"congestion response");
          if(s.AtTrafficSignal)Check(!LivingRoadPolicy.AllowHorn(profile,s,mode,60000),
              "stoplight silent unless provoked");
          var first=AutonomousTrafficPolicy.Select(profile,mode,12f,38f,22f,
            false,false,37);
          var altered=LivingRoadPolicy.VariedScene(first,first,2,profile,s);
          Check(altered!=AutonomousScene.None,"variety never erases scene");
          var reply=LivingRoadPolicy.Reply(profile,false,false,mode);
          Check(reply!=CourtesyReply.None,"ambient social reply possible");
          Check(LivingRoadPolicy.Reply(profile,false,true,mode)==CourtesyReply.None,
              "emergency no social reply");
          s.DistanceAhead=80f;
          s.NearCrash=false;s.Siren=false;s.Rain=false;s.Night=false;
          s.Jam=false;s.AtTrafficSignal=false;
        }
      }
    }
    var calm=ProfileCatalog.All[0];
    s.DistanceAhead=90;s.AtTrafficSignal=true;s.Siren=false;
    Check(!LivingRoadPolicy.AllowHorn(calm,s,TrafficMode.Realistic,25000),
      "patient driver does not honk at light");
    s.AtTrafficSignal=false;s.Siren=true;
    Check(!LivingRoadPolicy.AllowHorn(calm,s,TrafficMode.Chaos,25000),
      "siren keeps ambient horn quiet");
    Check(LivingRoadPolicy.Reply(calm,true,false,TrafficMode.Chaos)==CourtesyReply.Indicator,
      "courtesy response in close road");
    report.Add("PASS V4 LivingRoad policy: "+checks+" checks across 60 personalities x 3 modes x 9 traffic situations");
    return checks;
  }
}
