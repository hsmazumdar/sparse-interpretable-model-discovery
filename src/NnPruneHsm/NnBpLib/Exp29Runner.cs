using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace VnnBp.VnnBpLib
{
    /// <summary>
    /// Experiment 29 (SRBench bridge). Train, prune and export the Exp27 HSM configuration
    /// (product bank, step clip 0.1, no sine unit) on an arbitrary N-input CSV (header, last column = y).
    /// Inputs are min-max scaled to [-1,1] and the target z-scored, using training statistics; a seeded 20% of the
    /// training rows is held out as the pruning validation strip. The test CSV is only predicted.
    /// Outputs: exported_equation.txt (scaled units), net_io.txt (input/output neuron ids + scaling),
    /// pred_test.csv (raw units), runtime.txt, diverged.txt when non-finite.
    /// </summary>
    public static class Exp29Runner
    {
        public static int Run(string[] args)
        {
            string train = Arg(args, "--train", null), test = Arg(args, "--test", null), outDir = Arg(args, "--out", null);
            int seed = int.Parse(Arg(args, "--seed", "1"), CultureInfo.InvariantCulture);
            double clip = double.Parse(Arg(args, "--clip", "0.1"), CultureInfo.InvariantCulture);
            int H = int.Parse(Arg(args, "--hidden", "22"), CultureInfo.InvariantCulture);
            int epochs = int.Parse(Arg(args, "--epochs", "150"), CultureInfo.InvariantCulture);
            int retrain = int.Parse(Arg(args, "--retrain", "5000"), CultureInfo.InvariantCulture);
            double pruneFactor = double.Parse(Arg(args, "--prune", "1.1"), CultureInfo.InvariantCulture);
            // Exp30: --tol T accepts a prune step while val MSE <= dense + T (z-units); --nosig 1 first tries to
            // remove sigmoid units/edges (same tolerance) so the pruned net is a polynomial.
            double absTol = double.Parse(Arg(args, "--tol", "0"), CultureInfo.InvariantCulture);
            bool noSig = Arg(args, "--nosig", "0") == "1";
            if (train == null || test == null || outDir == null)
            {
                Console.WriteLine("usage: srcsv --train a.csv --test b.csv --out dir [--seed s --clip 0.1 --hidden 22 --epochs 150 --retrain 5000]");
                return 2;
            }
            Directory.CreateDirectory(outDir);
            Stopwatch sw = Stopwatch.StartNew();
            string[] names; double[][] tr = ReadCsv(train, out names); double[][] te = ReadCsv(test, out names);
            int nIn = names.Length - 1;
            double[] mu = new double[nIn + 1], sd = new double[nIn + 1];
            for (int c = 0; c <= nIn; c++)
            {
                double m = tr.Average(r => r[c]);
                double v = tr.Average(r => (r[c] - m) * (r[c] - m));
                mu[c] = m; sd[c] = v > 1e-300 ? Math.Sqrt(v) : 1.0;
                if (c < nIn)
                {
                    // inputs: min-max to [-1,1] (the domain the HSM bank was designed on; z-scores let the
                    // cascaded square units blow up on outlying rows). Target: z-score.
                    double lo = tr.Min(r => r[c]), hi = tr.Max(r => r[c]);
                    mu[c] = 0.5 * (lo + hi); sd[c] = hi > lo ? 0.5 * (hi - lo) : 1.0;
                }
            }
            Func<double[], double[]> zx = r => Enumerable.Range(0, nIn).Select(c => (r[c] - mu[c]) / sd[c]).ToArray();
            int n = tr.Length;
            int[] ord = Enumerable.Range(0, n).ToArray();
            Random rng = new Random(seed);
            for (int k = n - 1; k > 0; k--) { int j = rng.Next(k + 1); int t = ord[k]; ord[k] = ord[j]; ord[j] = t; }
            int nVal = Math.Max(1, n / 5);
            DatasetSplit split = new DatasetSplit();
            split.ValIn = ord.Take(nVal).Select(i => zx(tr[i])).ToArray();
            split.ValOut = ord.Take(nVal).Select(i => new[] { (tr[i][nIn] - mu[nIn]) / sd[nIn] }).ToArray();
            split.TrainIn = ord.Skip(nVal).Select(i => zx(tr[i])).ToArray();
            split.TrainOut = ord.Skip(nVal).Select(i => new[] { (tr[i][nIn] - mu[nIn]) / sd[nIn] }).ToArray();
            split.TestIn = te.Select(zx).ToArray();
            split.TestOut = te.Select(r => new[] { (r[nIn] - mu[nIn]) / sd[nIn] }).ToArray();

            int pairs = nIn * (nIn - 1) / 2;
            int lin = 3, sig = 3, q4 = 3, q7 = H - 9;
            if (q7 < pairs + 2) { q7 = pairs + 2; H = lin + sig + q4 + q7; }
            VnnBpNet net = PiNetworkBuilder.CreateNDOperatorBank("Exp29", nIn, H, lin, sig, q4, q7, seed);
            int nProd = PiNetworkBuilder.InstallPairProducts(net);
            net.lossType = LossType.MeanSquaredError; net.eta = 0.05; net.etab = 0.05; net.gradClip = clip;

            TrainingOptions to = new TrainingOptions();
            to.LearningRate = net.eta; to.LossType = LossType.MeanSquaredError; to.ShuffleEachEpoch = true;
            for (int e = 0; e < epochs; e++) { to.RandomSeed = seed * 1000 + e; net.TrainEpoch(split.TrainIn, split.TrainOut, to); }
            double denseVal = net.Evaluate(split.ValIn, split.ValOut).Loss;
            double denseTime = sw.Elapsed.TotalSeconds;
            ResearchLogger logger = new ResearchLogger(outDir);
            if (noSig)
            {
                double allowed = Math.Max(denseVal * pruneFactor, denseVal + absTol);
                PiExperimentRunner.PruneSigmoidPathsForCanonical(net, split, pruneFactor, retrain, seed, logger, net.eta, allowed / pruneFactor);
            }
            PiExperimentRunner.PruneWithLockedBaseline(net, split, pruneFactor, retrain, seed, logger, net.eta, absTol);
            double prunedVal = net.Evaluate(split.ValIn, split.ValOut).Loss;

            File.WriteAllText(Path.Combine(outDir, "exported_equation.txt"), net.ExportEquation());
            StringBuilder io = new StringBuilder();
            io.AppendLine("inputs=" + string.Join(",", net.inputs.Select(x => "n" + x.sno)));
            io.AppendLine("output=n" + net.outputs[0].sno);
            io.AppendLine("names=" + string.Join(",", names));
            io.AppendLine("mu=" + string.Join(",", mu.Select(v => v.ToString("R", CultureInfo.InvariantCulture))));
            io.AppendLine("sd=" + string.Join(",", sd.Select(v => v.ToString("R", CultureInfo.InvariantCulture))));
            int active = 0; for (int c = 0; c < net.maxConnections; c++) if (net.conn[c].wgt != 0.0) active++;
            io.AppendLine("hidden=" + H + " products=" + nProd + " active_conns=" + active + " maxConnections=" + net.maxConnections);
            io.AppendLine("dense_val=" + denseVal.ToString("R", CultureInfo.InvariantCulture) + " pruned_val=" + prunedVal.ToString("R", CultureInfo.InvariantCulture));
            File.WriteAllText(Path.Combine(outDir, "net_io.txt"), io.ToString());

            bool bad = false;
            StringBuilder pr = new StringBuilder("y,yhat\n");
            for (int s = 0; s < te.Length; s++)
            {
                for (int c = 0; c < nIn; c++) net.inputs[c].value = split.TestIn[s][c];
                net.UpdateNet();
                double yh = net.neuron[net.outputs[0].sno].nuOut * sd[nIn] + mu[nIn];
                if (!NnMath.IsFinite(yh)) bad = true;
                pr.Append(te[s][nIn].ToString("R", CultureInfo.InvariantCulture)).Append(',').Append(yh.ToString("R", CultureInfo.InvariantCulture)).Append('\n');
            }
            File.WriteAllText(Path.Combine(outDir, "pred_test.csv"), pr.ToString());
            for (int c = 0; c < net.maxConnections; c++) if (!NnMath.IsFinite(net.conn[c].wgt)) bad = true;
            if (bad) File.WriteAllText(Path.Combine(outDir, "diverged.txt"), "1\n");
            sw.Stop();
            File.WriteAllText(Path.Combine(outDir, "runtime.txt"),
                sw.Elapsed.TotalSeconds.ToString("G6", CultureInfo.InvariantCulture) + "\ndense=" + denseTime.ToString("G6", CultureInfo.InvariantCulture) + "\n");
            Console.WriteLine("srcsv " + outDir + (bad ? " NONFINITE" : " ok") + " " + sw.Elapsed.TotalSeconds.ToString("F1", CultureInfo.InvariantCulture) + "s");
            return 0;
        }

        private static string Arg(string[] a, string k, string d)
        {
            for (int i = 0; i + 1 < a.Length; i++) if (a[i] == k) return a[i + 1];
            return d;
        }

        private static double[][] ReadCsv(string path, out string[] names)
        {
            string[] lines = File.ReadAllLines(path);
            names = lines[0].Split(',');
            List<double[]> rows = new List<double[]>();
            for (int i = 1; i < lines.Length; i++)
            {
                if (lines[i].Trim().Length == 0) continue;
                rows.Add(lines[i].Split(',').Select(s => double.Parse(s, CultureInfo.InvariantCulture)).ToArray());
            }
            return rows.ToArray();
        }
    }
}
