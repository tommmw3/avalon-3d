using System;
using System.Linq;
using Avalon.Core;

int players = args.Length > 0 ? int.Parse(args[0]) : 7;
int seed    = args.Length > 1 ? int.Parse(args[1]) : 42;
var cfg = new RoleConfig { UsePercival=true, UseMorgana=true };
var r = BotRunner.RunFullGame(players, cfg, seed, log: true);
Console.WriteLine($"=== Avalon {players}p seed={seed} ===");
foreach (var line in r.Log) Console.WriteLine(line);
Console.WriteLine();
Console.WriteLine($"Winner: {r.Winner}  Missions played: {r.Missions}");
