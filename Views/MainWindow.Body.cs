using System;
using System.Globalization;
using System.Linq;
using Avalonia.Input;
using CritterWars.World;

namespace CritterWars.Views;

public partial class MainWindow
{
    private readonly bool[,] finePlacement=new bool[2,2];
    private readonly int[] gaitRequest=new int[2];
    private readonly long[] gaitChange=new long[2];
    private readonly bool[,] gripCommand=new bool[2,2];
    private readonly float[,] holdTargets=new float[2,21];
    private static readonly string[] touchNames=["Rumpf",
        ..new[]{"Links","Rechts"}.SelectMany(s=>new[]{"Oberarm","Ellenbogen","Unterarm","Handgehäuse","Backe 0","Backe 1"}.Select(p=>$"{s} · {p}")),
        ..new[]{"A","B"}.SelectMany(g=>new[]{"hinten","Mitte","vorn"}.SelectMany(p=>new[]{$"{g} {p} · Fuß",$"{g} {p} · Schaft"})),
        "Schwanzbasis","Distaler Schwanz","Stachelspitze"];
    private static readonly string[] axisNames=["A · links","A · rechts","B · links","B · rechts",
        ..new[]{"Links","Rechts"}.SelectMany(side=>new[]{"Schulter schwenken","Schulter heben","Ellenbogen","Rollen","Nicken","Schwenken","Klemmen"}.Select(j=>side+" · "+j)),
        "Stachel · Schwenken","Stachel · Heben","Stachel · Beugen"];
    private void SetupBodyControls()
    {
        BodySelectors.IsVisible=true; AxisSelect.ItemsSource=axisNames;
        TouchSelect.ItemsSource=touchNames; TouchSelect.SelectedIndex=0;
        EyeResolution.ItemsSource=new[]{"160 × 120","320 × 240","640 × 480"}; EyeResolution.SelectedIndex=1;
        HandSelect.ItemsSource=new[]{"Linke Klaue","Rechte Klaue"}; HandSelect.SelectedIndex=0;
        StoreSelect.ItemsSource=new[]{"Lager 0","Lager 1","Lager 2","Lager 3"}; StoreSelect.SelectedIndex=0;
        GripHint.Text="Q/E Schulter schwenken, R/F Schulter neigen, T/G Ellenbogen beugen. J/K bewegt die ausgewählte Achse. Umschalt dosiert fein. Greifen hält die gewählte Klaue geschlossen, Ablegen öffnet sie.";
    }
    private Command BodyControls()
    {
        var a=Animal; int hand=Math.Max(0,HandSelect.SelectedIndex);
        int Dir(Key plus,Key minus)=>(keys.Contains(plus)?1:0)-(keys.Contains(minus)?1:0);
        float rate=keys.Contains(Key.LeftShift)||keys.Contains(Key.RightShift)?.13f:1;
        string template=TemplateSelect.SelectedItem as string??"brick";
        float scale=(float)a.Profile.Size;
        float readyJaw=Math.Clamp((.71f*scale-World.Config.Templates[template].Y-.03f)*.5f,-.32f*scale,0);
        var muscle=new float[42]; var positions=a.JointPositions(); var speeds=a.JointSpeeds();
        void Drive(int axis,float value)
        { muscle[2*axis]=Math.Clamp(value,0,1); muscle[2*axis+1]=Math.Clamp(-value,0,1); }
        int forward=Math.Clamp(Dir(Key.W,Key.S)+Dir(Key.Up,Key.Down),-1,1);
        int turning=Math.Clamp(Dir(Key.D,Key.A)+Dir(Key.Right,Key.Left),-1,1);
        int support=stand;
        if(forward!=0||turning!=0)
        {
            if(gaitRequest[selected]==a.Stand && World.Tick-gaitChange[selected]>=World.Config.Physics.Hz/2)
            { gaitRequest[selected]=1-a.Stand; gaitChange[selected]=World.Tick; }
            if(gaitRequest[selected]!=a.Stand) gaitChange[selected]=World.Tick;
            support=gaitRequest[selected];
            for(int g=0;g<2;g++) for(int side=0;side<2;side++)
                Drive(g*2+side,(g==a.Stand?-1:1)*(.72f*forward+(side==0?.65f:-.65f)*turning));
        }
        for(int i=4;i<21;i++)
        {
            if(i==10||i==17)
            {
                bool closed=gripCommand[selected,i==10?0:1];
                Drive(i,closed?1:Math.Clamp((readyJaw-positions[i])*7-speeds[i]*.3f,-1,1));
                continue;
            }
            int armAxis=i-(4+7*hand);
            int direction=armAxis switch { 0=>Dir(Key.E,Key.Q),1=>Dir(Key.F,Key.R),2=>Dir(Key.G,Key.T),_=>0 };
            if(i==AxisSelect.SelectedIndex) direction+=Dir(Key.K,Key.J);
            holdTargets[selected,i]=Math.Clamp(holdTargets[selected,i]+(float)World.Dt*direction*rate*1.6f,-2.8f,2.8f);
            Drive(i,(holdTargets[selected,i]-positions[i])*4-speeds[i]*.32f);
        }
        if(AxisSelect.SelectedIndex is >=0 and var axis && (axis<4 || axis is 10 or 17) && Dir(Key.K,Key.J)!=0)
            Drive(axis,Dir(Key.K,Key.J)*rate);
        if(a.Job?.Command.Kind=="craft" && a.Job.Command.Hand is {} craftingHand)
        {
            int jaw=craftingHand==0?10:17;
            if(a.Status.Reason=="close_jaws") { gripCommand[selected,craftingHand]=true; Drive(jaw,1); }
            else Drive(jaw,Math.Clamp((readyJaw-positions[jaw])*7-speeds[jaw]*.3f,-1,1));
        }
        if(keys.Any(key=>key is Key.Q or Key.E or Key.R or Key.F or Key.T or Key.G or Key.J or Key.K) || forward!=0 || turning!=0 || a.Held==null)
            finePlacement[selected,hand]=false;
        if(finePlacement[selected,hand]) Array.Clear(muscle,8+14*hand,12);
        return new(Stand:support,Muscles:muscle);
    }
    private void SendBody(string kind,Source? source)
    {
        int hand=Math.Max(0,HandSelect.SelectedIndex),slot=Math.Max(0,StoreSelect.SelectedIndex);
        finePlacement[selected,hand]=kind=="assist";
        if(kind=="grip") gripCommand[selected,hand]=true;
        if(kind=="drop") gripCommand[selected,hand]=false;
        var c=BodyControls() with { Kind=kind=="grip"?"idle":kind, Hand=hand, Store=slot, Amount=(double)(Quantity.Value??1) };
        if(source!=null && World.ContactHand(Animal,source)!=hand) { notice="Die gewählte Klaue berührt die Quelle nicht."; Refresh(); return; }
        if(kind=="eat") c=c with { Amount=Math.Min(c.Amount,Animal.Stores!.Amount(slot)) };
        if(kind=="craft")
        {
            string template=TemplateSelect.SelectedItem as string??"brick"; var amounts=new double[4];
            if(string.IsNullOrWhiteSpace(MixInput.Text))
            {
                var product=World.Config.Product(template,(string)RecipeSelect.SelectedItem!);
                foreach(var (id,v) in product.Ingredients)
                {
                    int i=Enumerable.Range(0,4).FirstOrDefault(i=>Animal.Stores!.Kind(i)==id,-1);
                    if(i<0) { notice="Zutat fehlt: "+ResourceName(id); Refresh(); return; } amounts[i]=v;
                }
            }
            else
            {
                var fields=MixInput.Text.Split(' ',StringSplitOptions.RemoveEmptyEntries);
                if(fields.Length!=4 || Enumerable.Range(0,4).Any(i=>!double.TryParse(fields[i].Replace(',','.'),NumberStyles.Float,
                    CultureInfo.InvariantCulture,out amounts[i]) || !double.IsFinite(amounts[i]) || amounts[i]<0))
                { notice="Vier nichtnegative Lagermengen eingeben."; Refresh(); return; }
            }
            c=c with { Template=template,Portions=amounts };
        }
        var result=session.Input(new(World.Episode,World.Tick,selected,c)); notice=result=="accepted"?null:Explain(result);
        Refresh();
    }
    private void RefreshBody()
    {
        var a=Animal; var stores=a.Stores!; int slot=Math.Max(0,StoreSelect.SelectedIndex);
        BagLabel.Text=string.Join("   ",Enumerable.Range(0,4).Select(i=>$"{i}: {stores.Kind(i)??"leer"} {stores.Volume(i):0.##}/{stores.Capacity(i):0.##}"));
        EatButton.IsEnabled=a.Controller==Controller.Human && a.Job==null && stores.Amount(slot)>0;
        EatButton.Content="Aus gewähltem Lager essen";
        MealLabel.Text=$"Verdauung {a.PendingEnergy:0.#} J · ausgeschiedene Restmasse {a.ExcretedMass:0.###} kg";
        SmellLabel.Text=string.Join("\n",Enumerable.Range(0,2).Select(h=>(h==0?"L  ":"R  ")+string.Join(" ",World.ClawScents(a,h).Select(v=>v.ToString("0.00")))));
        var axis=a.AxisReading(Math.Max(0,AxisSelect.SelectedIndex));
        string unit=axis.Linear?"m":"rad", load=axis.Linear?"N":"Nm";
        JointLabel.Text=$"Stellung {axis.Position:F3} {unit} · Geschwindigkeit {axis.Velocity:F3} {unit}/s\n"+
            $"Muskel +   {axis.PositiveLoad*axis.Capacity:F2} {load} ({axis.PositiveLoad:F3}) · Länge {axis.PositiveLength:F3}\n"+
            $"Muskel −   {axis.NegativeLoad*axis.Capacity:F2} {load} ({axis.NegativeLoad:F3}) · Länge {axis.NegativeLength:F3}";
        var reading=a.Skin[Math.Max(0,TouchSelect.SelectedIndex)];
        float Norm(float n)=>BodyChannels.Normalize(n,World.Config.Body!.Contacts.TouchReferenceForce);
        var f=reading.Force;
        TouchLabel.Text=$"{(reading.Contact?"Berührt":"Frei")} · Tick {World.Tick}\n"+
            $"Lokal X/Y/Z  {f.X:F2} / {f.Y:F2} / {f.Z:F2} N\nNormiert  {Norm(f.X):F3} / {Norm(f.Y):F3} / {Norm(f.Z):F3}\n"+
            $"Normallast {reading.Normal:F2} N ({Norm(reading.Normal):F3})";
        TouchSummary.Text="Berührte Zonen · "+string.Join(", ",touchNames.Where((_,i)=>a.Skin[i].Contact));
        MetricsLabel.Text=$"{World.TickMs:0.00} ms/Tick · TCP {server?.Port}";
        if(a.Held!=null) PlaceLabel.Text=displayed?.Valid==true?"Stein im Fangbereich":"Stein in der Klaue";
    }
}
