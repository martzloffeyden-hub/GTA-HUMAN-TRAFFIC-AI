// HumanTrafficAI V5 - road law policy checks (no game runtime).
using System;
using System.Collections.Generic;
using HumanTrafficAI;
public static class RoadLawTests
{
  private static int checks;
  private static void Check(bool value,string description)
  {
    if(!value)throw new Exception("V5 ROAD LAW FAIL: "+description);
    checks++;
  }
  public static int Run(List<string> report)
  {
    checks=0;
    Check(RoadLawPolicy.Classify("Del Perro Fwy")==RoadKind.Freeway,"freeway name");
    Check(RoadLawPolicy.Classify("Los Santos Freeway")==RoadKind.Freeway,"freeway full name");
    Check(RoadLawPolicy.Classify("Great Ocean Hwy")==RoadKind.Highway,"highway name");
    Check(RoadLawPolicy.Classify("Route 68")==RoadKind.Highway,"route name");
    Check(RoadLawPolicy.Classify("Vespucci Blvd")==RoadKind.Avenue,"boulevard");
    Check(RoadLawPolicy.Classify("Alta St")==RoadKind.Street,"city street");
    Check(RoadLawPolicy.Classify("Senora Rd")==RoadKind.Rural,"rural road");
    Check(RoadLawPolicy.Classify("")==RoadKind.Street,"unknown street is a street");
    Check(RoadLawPolicy.Classify("Fwyland Ave")==RoadKind.Avenue,"word match, not substring");
    Check(RoadLawPolicy.LimitKmh(RoadKind.Freeway)==105&&RoadLawPolicy.LimitKmh(RoadKind.Street)==48,"posted limits");
    Check(RoadLawPolicy.PersonalOverspeed(100,0)==.30f&&RoadLawPolicy.PersonalOverspeed(0,100)==-.12f,"overspeed bounded");
    float calm=RoadLawPolicy.TargetKmh(105,.04f,0f,false,false,false,false);
    Check(calm>105f&&calm<115f,"freeway traffic a bit over 105");
    Check(RoadLawPolicy.TargetKmh(105,.04f,1f,false,false,false,false)<calm*.85f,"rain slows traffic");
    Check(RoadLawPolicy.TargetKmh(105,.04f,0f,true,false,false,false)<calm*.8f,"fog slows traffic");
    Check(RoadLawPolicy.TargetKmh(105,.04f,0f,false,false,true,false)<calm*.8f,"rush hour congestion");
    Check(RoadLawPolicy.TargetKmh(48,.04f,0f,false,false,false,true)>RoadLawPolicy.TargetKmh(48,.04f,0f,false,false,false,false),"drunks speed");
    Check(RoadLawPolicy.RushHour(8)&&RoadLawPolicy.RushHour(17)&&!RoadLawPolicy.RushHour(13),"rush hours");
    Check(RoadLawPolicy.Drunk(23,.05)&&!RoadLawPolicy.Drunk(14,.05),"drunks at night only");
    Check(Math.Abs(RoadLawPolicy.Weave(3f,1f))<=.19f,"weave bounded");
    Check(RoadLawPolicy.Speeding(80f,48)&&!RoadLawPolicy.Speeding(55f,48),"speeding threshold");
    Check(RoadLawPolicy.InPathOf(0f,30f,0f,1f)&&!RoadLawPolicy.InPathOf(0f,-30f,0f,1f)&&!RoadLawPolicy.InPathOf(20f,30f,0f,1f),"in the path of a siren");
    Check(RoadLawPolicy.FineDollars(10f)==150&&RoadLawPolicy.FineDollars(50f)==800,"fines");
    report.Add("PASS V5 RoadLaw policy: "+checks+" checks");
    return checks;
  }
}
