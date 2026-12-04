using CritterWars.World;

var config = Definitions.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "default.json")));
if(args.Contains("--endurance")) { Endurance.Run(config); return; }
if(args.Contains("--touch") || args.Contains("--touch-benchmark")) { TouchChecks.Run(config); return; }
if(args.Contains("--gait")) { GaitChecks.Run(config); return; }
if(args.Contains("--tools")) { ToolChecks.Run(config); return; }
if(args.Contains("--senses")) { SensorChecks.Run(config); return; }
if(args.Contains("--stack")) { StackChecks.Run(config,0); StackChecks.Run(config,1); return; }
var world = new Simulation(config with { Version=2,Body=null }, seed: 1);
var result = world.Submit(new(world.Episode, world.Tick, 0, new("collect", Resource: "lehm", Amount: 2)));
if (result != "accepted") throw new Exception(result);
do world.Step(); while (world.Animals[0].Job != null);
if (world.Animals[0].Inventory.GetValueOrDefault("lehm") != 2) throw new Exception("Lehm fehlt");
Console.WriteLine($"{world.Arena.Columns} × {world.Arena.Rows}, Tick {world.Tick}, 2 Lehm gesammelt.");
MechanicsChecks.Run(config);
using var current=new Simulation(config);
for(int i=0;i<120;i++) current.Step();
var observation=System.Text.Json.JsonSerializer.SerializeToElement(current.Observe(0),Definitions.Json);
if(observation.GetProperty("signals").GetArrayLength()!=178) throw new Exception("Körperkanäle");
Console.WriteLine($"Körper nach zwei Sekunden: {current.Animals[0].Position}, Höhe {current.Animals[0].Height:F3}, {current.Feet(current.Animals[0]).Count(f=>f.Contact)} Fußkontakte");
BodyChecks.Run(config);
SensorChecks.Run(config);
ToolChecks.Run(config);
TouchChecks.Run(config);
GaitChecks.Run(config);
StackChecks.Run(config,0);
StackChecks.Run(config,1);
