// Hsm 29112026 (Step 8): Experiment 40 - automatic batch runs of the NEW method
//   random multi-row Partly Conn net + random mixed neuron types + training + auto prune (Steps 1-7)
// over several target shapes, neuron-type settings and seeds. No GUI clicks, no hand fitting:
// every number in results.csv comes from training and the automatic prune gate only.
//
//   NnPruneHsm.exe --exp40 [--seeds 10] [--targets circle,ellipse,line,xor,ring]
//                          [--configs mixed,sigmoid] [--layers 10,10] [--pct 40] [--samples 2000]
//
// Output: <project>\Results\Exp40_MixedTypes\<yyyyMMdd_HHmm>\results.csv, summary.md, STATUS.txt and one
// folder per run (auto_prune_log.csv, final_equation.txt).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;

namespace VnnBp.VnnBpLib
{
    public static class Exp40Runner
    {
        static readonly CultureInfo IC = CultureInfo.InvariantCulture;

        public static int Run(string[] args)
        {
            int seeds = 30, samples = 2000;
            double pct = 40;
            string layers = "10,10";
            string[] targets = new string[] { "circle", "ellipse", "line", "xor", "ring" };
            string[] configs = new string[] { "mixed", "sigmoid" };
            string mixPool = "y=x:20,exp+:20,exp+-:20,sqrt:20,sq:20";
            for (int i = 1; args != null && i < args.Length; i++)
            {
                string a = args[i];
                string v = i + 1 < args.Length ? args[i + 1] : "";
                if (a == "--seeds") { seeds = Math.Max(1, int.Parse(v, IC)); i++; }
                else if (a == "--samples") { samples = Math.Max(200, int.Parse(v, IC)); i++; }
                else if (a == "--pct") { pct = double.Parse(v, IC); i++; }
                else if (a == "--layers") { layers = v; i++; }
                else if (a == "--targets") { targets = v.Split(','); i++; }
                else if (a == "--configs") { configs = v.Split(','); i++; }
                else if (a == "--pool") { mixPool = v; i++; }
            }

            string root = FindProjectRoot();
            string outDir = Path.Combine(root, "Results", "Exp40_MixedTypes", DateTime.Now.ToString("yyyyMMdd_HHmm", IC));
            Directory.CreateDirectory(outDir);
            string csv = Path.Combine(outDir, "results.csv");
            File.WriteAllText(csv, "target,config,seed,layers,pct,conns0,neurons0,types0,train_epochs,val_acc_dense,test_acc_dense," +
                "pruned,rounds,stop,conns,neurons,hidden_types_kept,quad_hidden,direct_in_out,test_acc,val_loss,ideal,detail,conns_built,equiv,fit_cx,fit_cy,fit_ratio,fit_cross,grid_agree,seconds\r\n");
            StringBuilder con = new StringBuilder();
            Log(con, outDir, "Exp40 mixed neuron types + auto prune: seeds=" + seeds + " targets=" + string.Join(",", targets) +
                " configs=" + string.Join(",", configs) + " layers=" + layers + " pct=" + pct.ToString(IC) + " samples=" + samples);

            List<string[]> rows = new List<string[]>();
            int total = seeds * targets.Length * configs.Length, done = 0;
            foreach (string target in targets)
            {
                double[][] xin, xout;
                MakeData(target.Trim(), samples, 777, out xin, out xout);
                foreach (string cfg in configs)
                {
                    for (int s = 1; s <= seeds; s++)
                    {
                        Stopwatch sw = Stopwatch.StartNew();
                        string runDir = Path.Combine(outDir, string.Format(IC, "{0}_{1}_s{2:00}", target.Trim(), cfg.Trim(), s));
                        Directory.CreateDirectory(runDir);
                        string[] r;
                        try
                        {
                            r = RunOne(target.Trim(), cfg.Trim(), s, layers, pct, mixPool, xin, xout, runDir);
                        }
                        catch (Exception ex)
                        {
                            r = new string[] { target, cfg, s.ToString(IC), "\"" + layers + "\"", pct.ToString(IC), "", "", "", "", "", "",
                                "error", "", Clean(ex.Message), "", "", "", "", "", "", "", "0", "", "", "0", "", "", "", "", "", "" };
                        }
                        sw.Stop();
                        r[r.Length - 1] = sw.Elapsed.TotalSeconds.ToString("F1", IC);
                        rows.Add(r);
                        File.AppendAllText(csv, string.Join(",", r) + "\r\n");
                        done++;
                        Log(con, outDir, string.Format(IC, "[{0}/{1}] {2} {3} seed {4}: conns {5}->{6} types [{7}] test acc {8} ideal={9} ({10}s)",
                            done, total, target, cfg, s, r[5], r[14], r[16], r[19], r[21] + " equiv=" + r[24], r[r.Length - 1]));
                    }
                }
            }
            string summary = Summary(rows, targets, configs);
            File.WriteAllText(Path.Combine(outDir, "summary.md"), summary);
            Log(con, outDir, summary);
            Log(con, outDir, "Experiment 40 complete.");
            return 0;
        }

        //**********************************************************
        static string[] RunOne(string target, string cfg, int seed, string layers, double pct, string pool,
                               double[][] xin, double[][] xout, string runDir)
        {
            DatasetSplit sp = DatasetSplit.CreateDefault(xin, xout, seed);
            // Step 10: save the exact split once per target and seed, so baselines (SINDy, PySR, MLP) use the same data
            string dataDir = Path.Combine(Directory.GetParent(runDir).FullName, "data");
            Directory.CreateDirectory(dataDir);
            string stem = Path.Combine(dataDir, string.Format(IC, "{0}_s{1:00}_", target, seed));
            if (!File.Exists(stem + "test.csv"))
            {
                SaveSplit(stem + "train.csv", sp.TrainIn, sp.TrainOut);
                SaveSplit(stem + "val.csv", sp.ValIn, sp.ValOut);
                SaveSplit(stem + "test.csv", sp.TestIn, sp.TestOut);
            }
            // ---- build a NEW random Partly Conn net (seeded: connections, types and weights)
            // Step 11: up to 3 training starts with different initial WEIGHTS (same connections and types) when the
            // validation accuracy stays below 0.95; learning rate halved (0.05 -> 0.00625) on each plateau.
            string lay = (target == "ring" && layers == "10,10") ? "10,10,10" : layers;
            int maxEpochs = target == "ring" ? 2000 : 600, patience = target == "ring" ? 300 : 100;
            VnnBpNet net = null;
            NetworkSnapshot best = null;
            int connsBuilt = 0, conns0 = 0, neurons0 = 0, ep = 0, starts = 0;
            string types0 = "";
            double startBestAcc = -1;
            NetworkSnapshot bestOfStarts = null;
            for (starts = 1; starts <= 3; starts++)
            {
                VnnBpNet.PartialPercent = pct;
                VnnBpNet.PartialSeed = 1000 + seed;
                VnnBpNet.WeightSeed = 5000 + seed + 100000 * (starts - 1);
                VnnBpNet.MixedTypes = cfg == "mixed";
                VnnBpNet.MixedTypePool = pool;
                net = new VnnBpNet("Exp40,2,1,Partly Conn," + lay);
                VnnBpNet.PartialSeed = 0;
                VnnBpNet.WeightSeed = 0;
                connsBuilt = net.maxConnections;
                // Step 8b: structural rules applied to the NEW net BEFORE training
                net.AllowNonlinearContraction = true;
                net.CleanupTopologyAfterPruning();
                net.lossType = LossType.MeanSquaredError;
                net.eta = 0.05; net.etab = 0.05;
                conns0 = net.maxConnections; neurons0 = net.maxNeurons;
                types0 = net.HiddenTypeSummary();

                // ---- train (epochs, early stop on validation, lr halved on plateau)
                TrainingOptions tr = new TrainingOptions();
                tr.LearningRate = 0.05; tr.LossType = LossType.MeanSquaredError; tr.ShuffleEachEpoch = true;
                double bestLoss = double.MaxValue; int sinceBest = 0;
                best = net.CreateCompleteSnapshot();
                for (ep = 1; ep <= maxEpochs; ep++)
                {
                    tr.RandomSeed = seed * 100000 + ep + 7777 * starts;
                    net.TrainEpoch(sp.TrainIn, sp.TrainOut, tr);
                    if (ep % 10 != 0) continue;
                    EvaluationResult ev = net.Evaluate(sp.ValIn, sp.ValOut);
                    if (ev.Loss < bestLoss * 0.99) { bestLoss = ev.Loss; sinceBest = 0; best = net.CreateCompleteSnapshot(); }
                    else sinceBest += 10;
                    if (ev.Accuracy >= 0.995) break;
                    if (sinceBest >= patience)
                    {
                        if (tr.LearningRate <= 0.00626) break;
                        tr.LearningRate *= 0.5;          // plateau: continue from the best net with half the rate
                        net.RestoreCompleteSnapshot(best);
                        sinceBest = 0;
                    }
                }
                net.RestoreCompleteSnapshot(best);
                double a = net.Evaluate(sp.ValIn, sp.ValOut).Accuracy;
                if (a > startBestAcc) { startBestAcc = a; bestOfStarts = net.CreateCompleteSnapshot(); }
                if (a >= 0.95) break;
            }
            if (starts > 3) starts = 3;
            best = bestOfStarts;
            net.RestoreCompleteSnapshot(best);
            double valAcc0 = net.Evaluate(sp.ValIn, sp.ValOut).Accuracy;
            double testAcc0 = net.Evaluate(sp.TestIn, sp.TestOut).Accuracy;
            File.WriteAllText(Path.Combine(runDir, "dense_equation.txt"), net.ExportEquation());

            string pruned = "no", stop = "", detail = "";
            int rounds = 0;
            if (valAcc0 < 0.95)
            {
                stop = "not trained (val acc " + valAcc0.ToString("F3", IC) + "; " + starts + " starts)";
            }
            else
            {
                // ---- auto prune: same settings and round loop as one Prune* press in the GUI (Steps 1-7)
                AutoPruneSettings st = new AutoPruneSettings();
                st.Seed = seed;
                // refuse if the reference after the start clean-up is far worse than the trained net (Step 7 check)
                st.MaxReferenceLoss = Math.Max(0.02, 2.0 * net.Evaluate(sp.ValIn, sp.ValOut).Loss);
                AutoPruneResult first = null, r = null;
                for (rounds = 1; rounds <= 10; rounds++)
                {
                    AutoPruner pr = new AutoPruner(net, sp.TrainIn, sp.TrainOut, sp.ValIn, sp.ValOut, st, runDir);
                    r = pr.Run();
                    if (first == null) first = r;
                    if (r.StopReason.StartsWith("refused")) { stop = r.StopReason; break; }
                    if (r.Accepted == 0) { stop = "converged"; break; }
                    if (first.ReferenceLoss > 0 && (r.ReferenceLoss > 3 * first.ReferenceLoss || r.FinalLoss > 3 * first.ReferenceLoss))
                    { stop = "drift stop"; break; }
                    if (rounds == 10) stop = "10 rounds";
                }
                if (rounds > 10) rounds = 10;
                pruned = "yes";
            }
            net.ValidateTopology();
            string eq = net.ExportEquation();
            File.WriteAllText(Path.Combine(runDir, "final_equation.txt"), eq);

            // ---- structure of the final net
            int quad = 0, hidden = 0, direct = 0;
            for (int i = 0; i < net.maxNeurons; i++)
                if (net.neuron[i].ihono == NuType.Hdn)
                {
                    hidden++;
                    if (net.neuron[i].funno == 4 || net.neuron[i].funno == 7) quad++;
                }
            int outNo = net.outputs[0].sno;
            for (int c = 0; c < net.maxConnections; c++)
                if (net.conn[c].dstNuNo == outNo && net.neuron[net.conn[c].srcNuNo].ihono == NuType.In) direct++;
            EvaluationResult evT = net.Evaluate(sp.TestIn, sp.TestOut);
            double valLoss = net.Evaluate(sp.ValIn, sp.ValOut).Loss;
            bool ideal = IsIdeal(target, net, quad, hidden, direct, evT.Accuracy, out detail);
            // Step 9 (i): judge the equation the net COMPUTES, not one particular wiring: fit a conic to the net's
            // own decision boundary (A x^2 + B xy + C y^2 + D x + E y = 1) and compare centre, axis ratio and
            // cross term with the true shape. sq + y=x neurons give (x-.5)^2 = x^2 - x + .25 and count here.
            double fcx, fcy, fratio, fcross, agree;
            FitBoundaryConic(net, target, out fcx, out fcy, out fratio, out fcross, out agree);
            bool equiv = IsEquivalent(target, quad, hidden, net.maxConnections, evT.Accuracy, fcx, fcy, fratio, fcross, agree);

            return new string[] {
                target, cfg, seed.ToString(IC), "\"" + lay + "\"", pct.ToString(IC),
                conns0.ToString(IC), neurons0.ToString(IC), Clean(types0), ep.ToString(IC),
                valAcc0.ToString("F4", IC), testAcc0.ToString("F4", IC),
                pruned, rounds.ToString(IC), Clean(stop),
                net.maxConnections.ToString(IC), net.maxNeurons.ToString(IC), Clean(net.HiddenTypeSummary()),
                quad.ToString(IC), direct.ToString(IC),
                evT.Accuracy.ToString("F4", IC), valLoss.ToString("G5", IC),
                ideal ? "1" : "0", Clean(detail), connsBuilt.ToString(IC),
                equiv ? "1" : "0", F(fcx), F(fcy), F(fratio), F(fcross), F(agree), "" };
        }

        //**********************************************************
        // "Ideal" = the textbook structure for the target, found by pruning alone.
        static bool IsIdeal(string target, VnnBpNet net, int quad, int hidden, int direct, double acc, out string detail)
        {
            detail = "";
            if (target == "circle" || target == "ellipse")
            {
                // one quadratic hidden neuron fed by x and y, the output fed only by it (3 connections)
                if (hidden == 1 && quad == 1 && net.maxConnections == 3 && direct == 0)
                {
                    double wx = 0, wy = 0;
                    for (int c = 0; c < net.maxConnections; c++)
                    {
                        if (net.neuron[net.conn[c].srcNuNo].ihono != NuType.In) continue;
                        if (net.conn[c].srcNuNo == net.inputs[0].sno) wx = net.conn[c].wgt;
                        else wy = net.conn[c].wgt;
                    }
                    double ratio = (wx != 0) ? wy / wx : 0;
                    detail = "wy/wx=" + ratio.ToString("F3", IC) + (target == "circle" ? " (true 1)" : " (true 3.06)");
                    return acc >= 0.95;
                }
                detail = "not the 1-quadratic form";
                return false;
            }
            if (target == "line")
            {
                // a straight boundary needs no quadratic neuron; best is x,y straight into the output
                detail = (hidden == 0 ? "inputs direct to output" : hidden + " hidden left") + ", quad=" + quad;
                return quad == 0 && acc >= 0.97;
            }
            detail = hidden + " hidden, quad=" + quad;
            return false;   // xor / ring: no single textbook form; judged on size and accuracy
        }

        //**********************************************************
        static string F(double v) { return double.IsNaN(v) ? "" : v.ToString("G4", IC); }

        static void SaveSplit(string path, double[][] xin, double[][] xout)
        {
            StringBuilder sb = new StringBuilder("x,y,t\r\n");
            for (int i = 0; i < xin.Length; i++)
                sb.AppendFormat(IC, "{0:R},{1:R},{2:R}\r\n", xin[i][0], xin[i][1], xout[i][0]);
            File.WriteAllText(path, sb.ToString());
        }

        // Step 9 (i): "equivalent" = compact net whose decision boundary is the true shape.
        static bool IsEquivalent(string target, int quad, int hidden, int conns, double acc,
                                 double cx, double cy, double ratio, double cross, double agree)
        {
            if (double.IsNaN(agree) || agree < 0.97 || acc < 0.95) return false;
            if (target == "circle" || target == "ellipse")
            {
                double trueRatio = target == "circle" ? 1.0 : 3.06;
                return quad >= 1 && hidden <= 4 && !double.IsNaN(ratio) &&
                       Math.Abs(cx - 0.5) <= 0.03 && Math.Abs(cy - 0.5) <= 0.03 &&
                       Math.Abs(ratio / trueRatio - 1.0) <= 0.15 && Math.Abs(cross) <= 0.15;
            }
            if (target == "line") return quad == 0;
            return false;
        }

        // Points where the net output crosses 0.5 on a 101x101 grid; least-squares conic through them.
        // ratio = C/A (= wy/wx of the textbook form), cross = |B|/sqrt(|A C|), agree = grid agreement with truth.
        static void FitBoundaryConic(VnnBpNet net, string target, out double cx, out double cy,
                                     out double ratio, out double cross, out double agree)
        {
            cx = cy = ratio = cross = agree = double.NaN;
            int G = 101;
            double[,] o = new double[G, G];
            int same = 0;
            for (int i = 0; i < G; i++)
                for (int j = 0; j < G; j++)
                {
                    double x = i / (double)(G - 1), y = j / (double)(G - 1);
                    net.inputs[0].value = x; net.inputs[1].value = y;
                    net.UpdateNet();
                    o[i, j] = net.neuron[net.outputs[0].sno].nuOut;
                    if (TrueLabel(target, x, y) == (o[i, j] >= 0.5 ? 1 : 0)) same++;
                }
            agree = same / (double)(G * G);
            double[,] M = new double[5, 5];
            double[] v = new double[5];
            int np = 0;
            for (int i = 0; i < G - 1; i++)
                for (int j = 0; j < G - 1; j++)
                {
                    bool a = o[i, j] >= 0.5;
                    double x = -1, y = -1;
                    if (a != (o[i + 1, j] >= 0.5))
                    {
                        double t = (0.5 - o[i, j]) / (o[i + 1, j] - o[i, j]);
                        x = (i + t) / (G - 1); y = j / (double)(G - 1);
                    }
                    else if (a != (o[i, j + 1] >= 0.5))
                    {
                        double t = (0.5 - o[i, j]) / (o[i, j + 1] - o[i, j]);
                        x = i / (double)(G - 1); y = (j + t) / (G - 1);
                    }
                    if (x < 0) continue;
                    double[] f = { x * x, x * y, y * y, x, y };
                    for (int p = 0; p < 5; p++)
                    {
                        v[p] += f[p];
                        for (int q = 0; q < 5; q++) M[p, q] += f[p] * f[q];
                    }
                    np++;
                }
            if (np < 12) return;
            double[] c = Solve(M, v);
            if (c == null) return;
            double A = c[0], B = c[1], C = c[2], D = c[3], E = c[4];
            double det = 4 * A * C - B * B;
            if (Math.Abs(det) < 1e-12 || Math.Abs(A) < 1e-12) return;
            cx = (B * E - 2 * C * D) / det;
            cy = (B * D - 2 * A * E) / det;
            ratio = C / A;
            cross = Math.Abs(B) / Math.Sqrt(Math.Abs(A * C) + 1e-300);
        }

        static double[] Solve(double[,] M, double[] v)
        {
            int n = v.Length;
            double[,] a = (double[,])M.Clone();
            double[] b = (double[])v.Clone();
            for (int k = 0; k < n; k++)
            {
                int piv = k;
                for (int r = k + 1; r < n; r++) if (Math.Abs(a[r, k]) > Math.Abs(a[piv, k])) piv = r;
                if (Math.Abs(a[piv, k]) < 1e-14) return null;
                if (piv != k)
                {
                    for (int q = 0; q < n; q++) { double t = a[k, q]; a[k, q] = a[piv, q]; a[piv, q] = t; }
                    double tb = b[k]; b[k] = b[piv]; b[piv] = tb;
                }
                for (int r = k + 1; r < n; r++)
                {
                    double f = a[r, k] / a[k, k];
                    for (int q = k; q < n; q++) a[r, q] -= f * a[k, q];
                    b[r] -= f * b[k];
                }
            }
            double[] x = new double[n];
            for (int k = n - 1; k >= 0; k--)
            {
                double s = b[k];
                for (int q = k + 1; q < n; q++) s -= a[k, q] * x[q];
                x[k] = s / a[k, k];
            }
            return x;
        }

        static int TrueLabel(string target, double x, double y)
        {
            double dx = x - 0.5, dy = y - 0.5;
            switch (target)
            {
                case "circle": return dx * dx + dy * dy <= 0.3 * 0.3 ? 1 : 0;
                case "ellipse": return (dx / 0.4) * (dx / 0.4) + (dy / 0.2286) * (dy / 0.2286) <= 1 ? 1 : 0;
                case "line": return y > 0.25 + 0.5 * x ? 1 : 0;
                case "xor": return dx * dy > 0 ? 1 : 0;
                case "ring": { double q = dx * dx + dy * dy; return (q >= 0.18 * 0.18 && q <= 0.38 * 0.38) ? 1 : 0; }
            }
            return 0;
        }

        //**********************************************************
        // Targets on [0,1]^2, labels 0/1 from geometry only.
        static void MakeData(string target, int n, int seed, out double[][] xin, out double[][] xout)
        {
            Random r = new Random(seed);
            xin = new double[n][]; xout = new double[n][];
            for (int i = 0; i < n; i++)
            {
                double x = r.NextDouble(), y = r.NextDouble(), dx = x - 0.5, dy = y - 0.5, t;
                switch (target)
                {
                    case "circle": t = dx * dx + dy * dy <= 0.3 * 0.3 ? 1 : 0; break;
                    case "ellipse": t = (dx / 0.4) * (dx / 0.4) + (dy / 0.2286) * (dy / 0.2286) <= 1 ? 1 : 0; break;  // (0.4/0.2286)^2 = 3.06
                    case "line": t = y > 0.25 + 0.5 * x ? 1 : 0; break;
                    case "xor": t = dx * dy > 0 ? 1 : 0; break;
                    case "ring": { double q = dx * dx + dy * dy; t = (q >= 0.18 * 0.18 && q <= 0.38 * 0.38) ? 1 : 0; } break;
                    default: throw new ArgumentException("unknown target " + target);
                }
                xin[i] = new double[] { x, y };
                xout[i] = new double[] { t };
            }
        }

        //**********************************************************
        static string Summary(List<string[]> rows, string[] targets, string[] configs)
        {
            StringBuilder sb = new StringBuilder();
            sb.AppendLine("# Exp40 summary (" + DateTime.Now.ToString("yyyy-MM-dd HH:mm", IC) + ")");
            sb.AppendLine();
            sb.AppendLine("| target | types | runs | pruned | ideal form | equivalent form | median conns start->end | median test acc | runs keeping a quadratic neuron |");
            sb.AppendLine("|---|---|---|---|---|---|---|---|---|");
            foreach (string t in targets)
                foreach (string c in configs)
                {
                    List<string[]> g = rows.FindAll(delegate (string[] x) { return x[0] == t.Trim() && x[1] == c.Trim(); });
                    if (g.Count == 0) continue;
                    int pruned = 0, ideal = 0, withQuad = 0, equiv = 0;
                    List<double> c0 = new List<double>(), c1 = new List<double>(), acc = new List<double>();
                    foreach (string[] x in g)
                    {
                        if (x[11] == "yes") pruned++;
                        if (x[21] == "1") ideal++;
                        if (x.Length > 24 && x[24] == "1") equiv++;
                        double v;
                        if (double.TryParse(x[17], NumberStyles.Float, IC, out v) && v > 0) withQuad++;
                        if (double.TryParse(x[5], NumberStyles.Float, IC, out v)) c0.Add(v);
                        if (double.TryParse(x[14], NumberStyles.Float, IC, out v)) c1.Add(v);
                        if (double.TryParse(x[19], NumberStyles.Float, IC, out v)) acc.Add(v);
                    }
                    sb.AppendLine(string.Format(IC, "| {0} | {1} | {2} | {3} | {4}/{2} | {9}/{2} | {5:F0} -> {6:F0} | {7:F3} | {8}/{2} |",
                        t, c, g.Count, pruned, ideal, Median(c0), Median(c1), Median(acc), withQuad, equiv));
                }
            return sb.ToString();
        }

        static double Median(List<double> v)
        {
            if (v.Count == 0) return double.NaN;
            v.Sort();
            return v.Count % 2 == 1 ? v[v.Count / 2] : 0.5 * (v[v.Count / 2 - 1] + v[v.Count / 2]);
        }

        static string Clean(string s)
        {
            if (s == null) return "";
            return s.Replace(",", ";").Replace("\r", " ").Replace("\n", " ");
        }

        static void Log(StringBuilder con, string dir, string line)
        {
            string l = DateTime.Now.ToString("HH:mm:ss", IC) + "  " + line;
            Console.WriteLine(l);
            con.AppendLine(l);
            try
            {
                File.WriteAllText(Path.Combine(dir, "STATUS.txt"), con.ToString());
            }
            catch { }
        }

        static string FindProjectRoot()
        {
            string d = AppDomain.CurrentDomain.BaseDirectory;
            for (int k = 0; k < 6 && d != null; k++)
            {
                if (File.Exists(Path.Combine(d, "NnPruneHsm.sln"))) return d;
                DirectoryInfo p = Directory.GetParent(d.TrimEnd('\\', '/'));
                d = p == null ? null : p.FullName;
            }
            return AppDomain.CurrentDomain.BaseDirectory;
        }
    }
}
