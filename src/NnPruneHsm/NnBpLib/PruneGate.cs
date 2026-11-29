// Hsm 24112026 (Step 1): automatic, feedback-gated "adventurous" pruning for NnPruneHsm.
//
// Idea (no hand-set threshold):
//  1. Control: from the current trained net, retrain ControlRuns times WITHOUT any cut (same number of
//     sample cycles a cut gets). The spread of their validation losses is the natural noise level of
//     "just retraining". The best control run becomes the reference net and its per-sample validation
//     losses r_i the fixed reference (fixed => no slow drift over many accepted cuts).
//  2. A cut is ACCEPTED if, after retraining, it is not measurably worse than the reference:
//         d_i = c_i - r_i,   mean(d) <= noise + SigmaGate * se(d)
//     se(d) = sd(d)/sqrt(n) is the paired standard error on the validation samples. So the tolerance
//     adapts by itself to the network, the data and the residual error level.
//  3. Near misses get more retraining (up to MaxRetrainRounds x RetrainCycles) before rejection;
//     hopeless cuts (e.g. output saturated) are rejected after the first round.
//  4. Every rejected cut is rolled back exactly (CreateCompleteSnapshot / RestoreCompleteSnapshot), so the
//     search can be bold: big magnitude cuts first (75%), growing again after a success, then whole
//     neurons, nonlinear neuron merges, every single connection, and random subsets. It stops only when a
//     complete pass of all cut kinds removes nothing, or MaxAttempts is reached.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace VnnBp.VnnBpLib
{
    public sealed class AutoPruneSettings
    {
        public int RetrainCycles = 10000;     // sample updates per retrain round (as the classic prune)
        public int MaxRetrainRounds = 3;      // near-miss cuts may get up to 3 x RetrainCycles
        public int ControlRuns = 3;           // do-nothing retrains that measure the noise level
        public double SigmaGate = 2.0;        // paired-test strictness (2 sigma)
        public int MaxAttempts = 100;         // cut attempts (each followed by retrain)
        public double StartFraction = 0.75;   // first magnitude cut: 75% of the connections
        public int RandomSubsetTries = 3;
        public int Seed = 42;
        // Hsm 29112026 (Step 7): a cut may raise the mean validation loss by at most this fraction of the
        // reference loss, however large the measured retrain noise is (an unstable net once gave noise 0.16
        // against a loss of 0.03, so every damaging cut passed).
        public double MaxRelativeIncrease = 0.10;
        // Hsm 29112026 (Step 7): "auto" refuses to prune a net whose reference loss is above this value
        // (badly trained nets were pruned to one connection). MSE units, 0.5*(y-t)^2 per sample; a trained
        // circle net is ~0.004. Set to 0 to switch the check off.
        public double MaxReferenceLoss = 0.02;
    }

    public sealed class AutoPruneResult
    {
        public int Attempts;
        public int Accepted;
        public int ConnectionsBefore, ConnectionsAfter;
        public int NeuronsBefore, NeuronsAfter;
        public double StartLoss;        // validation loss of the net handed in
        public double ReferenceLoss;    // after the best do-nothing control retrain
        public double NoiseLevel;       // spread of the control retrains
        public double FinalLoss;
        public string StopReason = "";
        public string LogPath = "";
    }

    public sealed class AutoPruner
    {
        private readonly VnnBpNet net;
        private readonly double[][] trIn, trOut, vaIn, vaOut;
        private readonly AutoPruneSettings st;
        private readonly string logPath;
        private double[] refLoss;
        private double noise;
        private int attempts;
        private int accepted;
        private bool pairedMode;          // Step 2: compare each cut with an uncut twin retrained the same way
        private bool headerWritten;

        /// <summary>Called after every attempt with a one-line status (for the GUI title bar).</summary>
        public Action<string> Progress;
        /// <summary>Called after every attempt: attempt, batch, connsBefore, connsAfter, refLoss, candLoss, accepted, cycles.</summary>
        public Action<int, int, int, int, double, double, bool, int> AttemptLogged;

        public AutoPruner(VnnBpNet net, double[][] trainIn, double[][] trainOut,
                          double[][] valIn, double[][] valOut, AutoPruneSettings settings, string logFolder)
        {
            if (net == null) throw new ArgumentNullException("net");
            this.net = net;
            trIn = trainIn; trOut = trainOut; vaIn = valIn; vaOut = valOut;
            st = settings ?? new AutoPruneSettings();
            if (string.IsNullOrEmpty(logFolder))
                logFolder = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
            if (!Directory.Exists(logFolder)) Directory.CreateDirectory(logFolder);
            logPath = Path.Combine(logFolder, "auto_prune_log.csv");
        }

        //**********************************************************
        public AutoPruneResult Run()
        {
            AutoPruneResult res = new AutoPruneResult();
            res.LogPath = logPath;
            res.ConnectionsBefore = net.maxConnections;
            res.NeuronsBefore = net.maxNeurons;
            bool oldContract = net.AllowNonlinearContraction;
            net.AllowNonlinearContraction = true;    // Step 3: Prof. Mazumdar's rule - every 1-in/1-out neuron -> one connection
            try
            {
                WriteLog("# auto prune started " + DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) +
                         string.Format(CultureInfo.InvariantCulture,
                         "  conns={0} neurons={1} retrainCycles={2} controlRuns={3} sigma={4} maxAttempts={5} hiddenTypes=[{6}]",
                         net.maxConnections, net.maxNeurons, st.RetrainCycles, st.ControlRuns, st.SigmaGate, st.MaxAttempts,
                         net.HiddenTypeSummary()));
                WriteHeader();

                // ---- 0. Exact cleanup of the starting net (dead neurons, exact linear merges only)
                net.CleanupTopologyAfterPruning();
                res.StartLoss = Mean(PerSampleLoss());

                // ---- 1. Do-nothing control retrains: noise level + reference
                NetworkSnapshot s0 = net.CreateCompleteSnapshot();
                NetworkSnapshot best = null;
                double bestMean = double.MaxValue, minMean = double.MaxValue, maxMean = double.MinValue;
                double[] bestLoss = null;
                int runs = Math.Max(1, st.ControlRuns);
                for (int k = 0; k < runs; k++)
                {
                    net.RestoreCompleteSnapshot(s0);
                    Retrain(st.Seed + 7919 * (k + 1));
                    double[] lk = PerSampleLoss();
                    double mk = Mean(lk);
                    if (mk < minMean) minMean = mk;
                    if (mk > maxMean) maxMean = mk;
                    if (mk < bestMean) { bestMean = mk; bestLoss = lk; best = net.CreateCompleteSnapshot(); }
                    WriteLog(string.Format(CultureInfo.InvariantCulture, "control{0},none,0,{1},{1},{2},{2},{3:G6},{3:G6},0,0,{4},1",
                        k + 1, net.maxConnections, net.maxNeurons, mk, st.RetrainCycles));
                }
                net.RestoreCompleteSnapshot(best);
                refLoss = bestLoss;
                noise = (runs > 1) ? (maxMean - minMean) : 0.0;
                res.ReferenceLoss = bestMean;
                res.NoiseLevel = noise;
                if (st.MaxReferenceLoss > 0 && bestMean > st.MaxReferenceLoss)   //Hsm 29112026 Step 7
                {
                    net.RestoreCompleteSnapshot(s0);     // leave the net exactly as it was handed in
                    res.StopReason = string.Format(CultureInfo.InvariantCulture,
                        "refused: net not trained well enough (reference loss {0:G4} > {1:G4}) - train further first",
                        bestMean, st.MaxReferenceLoss);
                    WriteLog("# " + res.StopReason);
                    return FinishRun(res);
                }
                Report("reference loss " + bestMean.ToString("G4", CultureInfo.InvariantCulture) +
                       ", noise " + noise.ToString("G3", CultureInfo.InvariantCulture));

                // ---- 2. Adventurous search
                res.StopReason = Search();
            }
            finally
            {
                net.AllowNonlinearContraction = oldContract;
            }
            return FinishRun(res);
        }

        //Hsm 29112026 Step 7: common end of Run (also used when the net is refused).
        private AutoPruneResult FinishRun(AutoPruneResult res)
        {
            res.Attempts = attempts;
            res.Accepted = accepted;
            res.ConnectionsAfter = net.maxConnections;
            res.NeuronsAfter = net.maxNeurons;
            res.FinalLoss = Mean(PerSampleLoss());
            WriteLog(string.Format(CultureInfo.InvariantCulture,
                "# finished: attempts={0} accepted={1} conns {2}->{3} neurons {4}->{5} loss start={6:G6} ref={7:G6} final={8:G6} noise={9:G4} stop={10} hiddenTypesKept=[{11}]",
                attempts, accepted, res.ConnectionsBefore, res.ConnectionsAfter, res.NeuronsBefore, res.NeuronsAfter,
                res.StartLoss, res.ReferenceLoss, res.FinalLoss, res.NoiseLevel, res.StopReason, net.HiddenTypeSummary()));
            return res;
        }

        //**********************************************************
        /// <summary>
        /// Hsm 24112026 (Step 2): one short pruning step for use DURING training ("early" / "noise" modes).
        /// Every attempt: snapshot S -> twin = S retrained without a cut -> candidate = S with the cut, retrained
        /// with the same seed and cycles -> accept if candidate is not worse than the twin (paired 2-sigma test
        /// on the validation samples). On rejection the net continues from the TWIN, so the training time is
        /// not lost and the error keeps going down. Returns the number of accepted cuts.
        /// </summary>
        public int PruneStepPaired(int budget, string tag)
        {
            bool oldContract = net.AllowNonlinearContraction;
            net.AllowNonlinearContraction = true;    // Step 3: rule enforced
            pairedMode = true;
            noise = 0;
            int acc0 = accepted;
            int start = attempts;
            try
            {
                WriteHeader();
                WriteLog(string.Format(CultureInfo.InvariantCulture,
                    "# {0} step at {1}: conns={2} neurons={3} trainNoise={4}",
                    tag, DateTime.Now.ToString("HH:mm:ss", CultureInfo.InvariantCulture),
                    net.maxConnections, net.maxNeurons, net.TrainNoise));
                net.CleanupTopologyAfterPruning();

                // A. magnitude cuts: half first, halve on failure, grow after success
                int k = Math.Max(1, net.maxConnections / 2);
                while (attempts - start < budget && net.maxConnections > 1)
                {
                    int kk = Math.Min(k, net.maxConnections - 1);
                    int n = kk;
                    if (TryCut("smallest", kk, delegate { net.remove_connections(n); }))
                        k = Math.Max(1, Math.Min(2 * kk, net.maxConnections / 2));
                    else if (kk > 1) k = Math.Max(1, kk / 2);
                    else break;
                }
                // B. whole hidden neurons, least important first (repeat while something is accepted)
                bool any = true;
                while (any && attempts - start < budget)
                {
                    any = false;
                    foreach (int h in HiddenNeuronsByImportance())
                    {
                        if (attempts - start >= budget) break;
                        if (TryRemoveNeuron(h)) { any = true; break; }
                    }
                }
                // C. nonlinear 1-in/1-out merges
                any = true;
                while (any && attempts - start < budget)
                {
                    any = false;
                    foreach (int h in MergeableNeurons())
                    {
                        if (attempts - start >= budget) break;
                        if (TryMergeNeuron(h)) { any = true; break; }
                    }
                }
            }
            finally
            {
                net.AllowNonlinearContraction = oldContract;
                pairedMode = false;
            }
            int got = accepted - acc0;
            WriteLog(string.Format(CultureInfo.InvariantCulture,
                "# {0} step done: attempts={1} accepted={2} conns={3} neurons={4}",
                tag, attempts - start, got, net.maxConnections, net.maxNeurons));
            return got;
        }

        public int TotalAttempts { get { return attempts; } }
        public int TotalAccepted { get { return accepted; } }

        //**********************************************************
        private string Search()
        {
            int k = Math.Max(1, (int)Math.Round(st.StartFraction * net.maxConnections));
            while (true)
            {
                if (attempts >= st.MaxAttempts) return "max attempts reached";
                if (net.maxConnections <= 1) return "one connection left";

                // A. magnitude cuts: big first, halve on failure, grow again after success
                bool progress = false;
                while (attempts < st.MaxAttempts && net.maxConnections > 1)
                {
                    int kk = Math.Min(k, net.maxConnections - 1);
                    int n = kk;
                    if (TryCut("smallest", kk, delegate { net.remove_connections(n); }))
                    {
                        progress = true;
                        k = Math.Max(1, Math.Min(2 * kk, (int)Math.Round(st.StartFraction * net.maxConnections)));
                    }
                    else if (kk > 1) k = Math.Max(1, kk / 2);
                    else break;
                }
                if (progress) { k = Math.Max(1, net.maxConnections / 2); continue; }
                if (attempts >= st.MaxAttempts) return "max attempts reached";

                // B. whole hidden neurons, least important first
                if (TryEach(HiddenNeuronsByImportance(), delegate (int key) { return TryRemoveNeuron(key); }))
                { k = Math.Max(1, net.maxConnections / 2); continue; }
                if (attempts >= st.MaxAttempts) return "max attempts reached";

                // B2. Hsm 29112026 (Step 10): SIMPLER NEURON TYPE (Occam): sq -> y=x, sqrt -> exp+. Accepted with the
                //     same gate (not measurably worse), so when a simpler type explains the data equally well, it wins.
                if (TryEach(SimplifiableNeurons(), delegate (int key) { return TrySimplifyNeuron(key); }))
                { k = Math.Max(1, net.maxConnections / 2); continue; }
                if (attempts >= st.MaxAttempts) return "max attempts reached";

                // C. nonlinear 1-in/1-out merges (formerly done blindly by the cleanup)
                if (TryEach(MergeableNeurons(), delegate (int key) { return TryMergeNeuron(key); }))
                { k = Math.Max(1, net.maxConnections / 2); continue; }
                if (attempts >= st.MaxAttempts) return "max attempts reached";

                // D. every single connection, ascending |w| (the smallest one was tried in A)
                List<int> singles = ConnectionKeysByMagnitude();
                if (singles.Count > 0) singles.RemoveAt(0);
                if (TryEach(singles, delegate (int key) { return TryRemoveConnection(key); }))
                { k = Math.Max(1, net.maxConnections / 2); continue; }
                if (attempts >= st.MaxAttempts) return "max attempts reached";

                // E. random subsets (connections that are only removable together)
                bool any = false;
                Random r = new Random(st.Seed + 104729 + attempts);
                for (int t = 0; t < st.RandomSubsetTries && attempts < st.MaxAttempts && net.maxConnections > 2; t++)
                {
                    int size = Math.Max(2, net.maxConnections / 4);
                    List<int> keys = ConnectionKeysByMagnitude();
                    for (int a = keys.Count - 1; a > 0; a--) { int b = r.Next(a + 1); int x = keys[a]; keys[a] = keys[b]; keys[b] = x; }
                    List<int> pick = keys.GetRange(0, Math.Min(size, keys.Count));
                    if (TryCut("random", pick.Count, delegate { RemoveConnectionKeys(pick); }))
                    { any = true; break; }
                }
                if (any) { k = Math.Max(1, net.maxConnections / 2); continue; }
                return "no cut of any kind passes the validation gate";
            }
        }

        // Try candidates in order until one is accepted (keys are re-checked because the net changes).
        private bool TryEach(List<int> keys, Func<int, bool> tryOne)
        {
            foreach (int key in keys)
            {
                if (attempts >= st.MaxAttempts) return false;
                if (tryOne(key)) return true;
            }
            return false;
        }

        //**********************************************************
        // Keys: a connection is identified by (src<<16)|dst, a neuron by its index at list time (lists are
        // rebuilt after every accepted cut, and a rejected cut restores the exact net, so indices stay valid).
        private bool TryRemoveConnection(int key)
        {
            if (FindConnection(key) < 0) return false;
            return TryCut("single", 1, delegate { RemoveConnectionKeys(new List<int> { key }); });
        }

        private bool TryRemoveNeuron(int nu)
        {
            if (!net.IsPrunableHiddenNeuron(nu)) return false;
            int cnt = 0;
            for (int c = 0; c < net.maxConnections; c++)
                if (net.conn[c].srcNuNo == nu || net.conn[c].dstNuNo == nu) cnt++;
            return TryCut("neuron" + nu, cnt, delegate
            {
                for (int c = 0; c < net.maxConnections; c++)
                    if (net.conn[c].srcNuNo == nu || net.conn[c].dstNuNo == nu)
                    { net.conn[c].srcNuNo = 9999; net.conn[c].dstNuNo = 9999; }
                net.sort_connections();
            });
        }

        //Hsm 29112026 (Step 10): type simplification. A type change removes nothing, so TryCut is told to accept
        //"no fewer connections/neurons" for this one cut (typeSimplified); the rollback restores the type.
        private bool typeSimplified = false;

        private static short SimplerType(short f)
        {
            if (f == 7) return 1;      // sq (y^2, linear output)  -> y=x
            if (f == 4) return 2;      // sqrt (quadratic-sigmoid) -> exp+ (sigmoid)
            return 0;
        }

        private List<int> SimplifiableNeurons()
        {
            List<int> list = new List<int>();
            for (int h = 0; h < net.maxNeurons; h++)
                if (net.IsPrunableHiddenNeuron(h) && SimplerType(net.neuron[h].funno) != 0)
                    list.Add(h);
            return list;
        }

        private bool TrySimplifyNeuron(int nu)
        {
            short f = net.neuron[nu].funno, g = SimplerType(f);
            if (g == 0) return false;
            typeSimplified = true;
            try
            {
                return TryCut("simplify" + nu + "_" + VnnBpNet.funName[f] + ">" + VnnBpNet.funName[g], 1,
                    delegate { net.neuron[nu].funno = g; });
            }
            finally
            {
                typeSimplified = false;
            }
        }

        private bool TryMergeNeuron(int nu)
        {
            return TryCut("merge" + nu, 1, delegate { net.TryContractNeuronAt(nu, true, true); });   //Step 9: sq too
        }

        //**********************************************************
        private bool TryCut(string kind, int size, Action cut)
        {
            if (pairedMode) return TryCutPaired(kind, size, cut);
            attempts++;
            int cBefore = net.maxConnections, nBefore = net.maxNeurons;
            NetworkSnapshot snap = net.CreateCompleteSnapshot();
            cut();
            net.CleanupTopologyAfterPruning();
            bool reduced = net.maxConnections < cBefore || net.maxNeurons < nBefore || typeSimplified;   //Step 10
            if (!reduced || !net.ValidateTopology().IsValid || !OutputsStillFed())
            {
                net.RestoreCompleteSnapshot(snap);
                Log(kind, size, cBefore, cBefore, nBefore, nBefore, double.NaN, 0, 0, 0, false);
                return false;
            }
            int cAfter = net.maxConnections, nAfter = net.maxNeurons;

            double meanD = double.MaxValue, prev = double.MaxValue, tol = 0, candMean = double.NaN;
            int cycles = 0;
            bool ok = false;
            for (int round = 0; round < Math.Max(1, st.MaxRetrainRounds); round++)
            {
                Retrain(st.Seed + 1000 * attempts + round);
                cycles += st.RetrainCycles;
                double[] c = PerSampleLoss();
                candMean = Mean(c);
                Gate(c, out meanD, out tol);
                if (meanD <= tol) { ok = true; break; }
                if (round == 0 && meanD > 10.0 * tol) break;      // hopeless (e.g. saturated output)
                if (round > 0 && meanD > 0.9 * prev) break;        // more retraining is not helping
                prev = meanD;
            }
            if (ok) accepted++;
            else net.RestoreCompleteSnapshot(snap);
            Log(kind, size, cBefore, ok ? cAfter : cBefore, nBefore, ok ? nAfter : nBefore,
                candMean, meanD, tol, cycles, ok);
            return ok;
        }

        // Step 2: cut vs uncut twin, both retrained from the same snapshot with the same seed and cycles.
        private bool TryCutPaired(string kind, int size, Action cut)
        {
            attempts++;
            int cBefore = net.maxConnections, nBefore = net.maxNeurons;
            int seed = st.Seed + 1000 * attempts;
            NetworkSnapshot snap = net.CreateCompleteSnapshot();

            Retrain(seed);                               // twin: no cut
            refLoss = PerSampleLoss();
            NetworkSnapshot twin = net.CreateCompleteSnapshot();

            net.RestoreCompleteSnapshot(snap);
            cut();
            net.CleanupTopologyAfterPruning();
            bool reduced = net.maxConnections < cBefore || net.maxNeurons < nBefore || typeSimplified;   //Step 10
            if (!reduced || !net.ValidateTopology().IsValid || !OutputsStillFed())
            {
                net.RestoreCompleteSnapshot(twin);
                Log(kind, size, cBefore, cBefore, nBefore, nBefore, double.NaN, 0, 0, st.RetrainCycles, false);
                return false;
            }
            int cAfter = net.maxConnections, nAfter = net.maxNeurons;
            Retrain(seed);                               // candidate: cut, same training
            double[] c = PerSampleLoss();
            double meanD, tol;
            Gate(c, out meanD, out tol);
            bool ok = meanD <= tol;
            if (ok) accepted++;
            else net.RestoreCompleteSnapshot(twin);      // continue from the trained twin
            Log(kind, size, cBefore, ok ? cAfter : cBefore, nBefore, ok ? nAfter : nBefore,
                Mean(c), meanD, tol, 2 * st.RetrainCycles, ok);
            return ok;
        }

        // Paired comparison with the fixed reference on the validation samples.
        private void Gate(double[] c, out double meanD, out double tol)
        {
            int n = Math.Min(c.Length, refLoss.Length);
            double s = 0, s2 = 0;
            for (int i = 0; i < n; i++) { double d = c[i] - refLoss[i]; s += d; s2 += d * d; }
            meanD = n > 0 ? s / n : 0;
            double var = n > 1 ? Math.Max(0, (s2 - n * meanD * meanD) / (n - 1)) : 0;
            double se = n > 0 ? Math.Sqrt(var / n) : 0;
            tol = noise + st.SigmaGate * se + 1e-12;
            if (st.MaxRelativeIncrease > 0)                              //Hsm 29112026 Step 7: cap
            {
                double cap = st.MaxRelativeIncrease * Mean(refLoss) + 1e-12;
                if (tol > cap) tol = cap;
            }
            if (double.IsNaN(meanD) || double.IsInfinity(meanD))
                meanD = double.MaxValue;                                 // a broken candidate never passes
        }

        //**********************************************************
        private void Retrain(int seed)
        {
            TrainingOptions o = new TrainingOptions();
            o.LearningRate = net.eta;
            o.RandomSeed = seed;
            o.ShuffleEachEpoch = true;
            o.LossType = net.lossType;
            net.FineTuneSampleCycles(trIn, trOut, st.RetrainCycles, o);
        }

        private double[] PerSampleLoss()
        {
            int n = vaIn.Length;
            double[] L = new double[n];
            for (int s = 0; s < n; s++)
            {
                for (int i = 0; i < net.maxInputs; i++) net.inputs[i].value = vaIn[s][i];
                for (int i = 0; i < net.maxOutputs; i++) net.outputs[i].value = vaOut[s][i];
                net.UpdateNet();
                double l = 0;
                for (int i = 0; i < net.maxOutputs; i++)
                {
                    double y = net.neuron[net.outputs[i].sno].nuOut;
                    double t = vaOut[s][i];
                    if (net.lossType == LossType.BinaryCrossEntropy)
                        l += NnMath.BinaryCrossEntropy(t, NnMath.Clamp01(y));
                    else
                        l += 0.5 * (y - t) * (y - t);
                }
                L[s] = l;
            }
            return L;
        }

        private static double Mean(double[] a)
        {
            if (a == null || a.Length == 0) return 0;
            double s = 0;
            for (int i = 0; i < a.Length; i++) s += a[i];
            return s / a.Length;
        }

        private bool OutputsStillFed()
        {
            for (int o = 0; o < net.maxOutputs; o++)
            {
                int sno = net.outputs[o].sno;
                bool fed = false;
                for (int c = 0; c < net.maxConnections && !fed; c++)
                    if (net.conn[c].dstNuNo == sno) fed = true;
                if (!fed) return false;
            }
            return true;
        }

        //**********************************************************
        private List<int> ConnectionKeysByMagnitude()
        {
            List<int> idx = new List<int>();
            for (int c = 0; c < net.maxConnections; c++) idx.Add(c);
            idx.Sort(delegate (int a, int b)
            {
                int r = Math.Abs(net.conn[a].wgt).CompareTo(Math.Abs(net.conn[b].wgt));
                return r != 0 ? r : a.CompareTo(b);
            });
            List<int> keys = new List<int>();
            foreach (int c in idx) keys.Add((net.conn[c].srcNuNo << 16) | (ushort)net.conn[c].dstNuNo);
            return keys;
        }

        private int FindConnection(int key)
        {
            for (int c = 0; c < net.maxConnections; c++)
                if (((net.conn[c].srcNuNo << 16) | (ushort)net.conn[c].dstNuNo) == key) return c;
            return -1;
        }

        private void RemoveConnectionKeys(List<int> keys)
        {
            foreach (int key in keys)
            {
                int c = FindConnection(key);
                if (c >= 0) { net.conn[c].srcNuNo = 9999; net.conn[c].dstNuNo = 9999; }
            }
            net.sort_connections();
        }

        // Importance of hidden neuron h = (sum of |outgoing weights|) x (spread of its output on validation data).
        private List<int> HiddenNeuronsByImportance()
        {
            int nN = net.maxNeurons;
            double[] sum = new double[nN], sum2 = new double[nN];
            int m = Math.Min(vaIn.Length, 500);
            for (int s = 0; s < m; s++)
            {
                for (int i = 0; i < net.maxInputs; i++) net.inputs[i].value = vaIn[s][i];
                net.UpdateNet();
                for (int h = 0; h < nN; h++) { double y = net.neuron[h].nuOut; sum[h] += y; sum2[h] += y * y; }
            }
            List<int> hid = new List<int>();
            Dictionary<int, double> imp = new Dictionary<int, double>();
            for (int h = 0; h < nN; h++)
            {
                if (!net.IsPrunableHiddenNeuron(h)) continue;
                double mu = m > 0 ? sum[h] / m : 0;
                double sd = m > 0 ? Math.Sqrt(Math.Max(0, sum2[h] / m - mu * mu)) : 0;
                double w = 0;
                for (int c = 0; c < net.maxConnections; c++)
                    if (net.conn[c].srcNuNo == h) w += Math.Abs(net.conn[c].wgt);
                hid.Add(h);
                imp[h] = w * sd;
            }
            hid.Sort(delegate (int a, int b) { return imp[a].CompareTo(imp[b]); });
            return hid;
        }

        private List<int> MergeableNeurons()
        {
            List<int> list = new List<int>();
            for (int h = 0; h < net.maxNeurons; h++)
            {
                if (!net.IsPrunableHiddenNeuron(h)) continue;
                short f = net.neuron[h].funno;
                if ((f < 2 || f > 4) && f != 7) continue;     // linear merges are already done exactly by the cleanup
                int ni = 0, no = 0;
                for (int c = 0; c < net.maxConnections; c++)
                {
                    if (net.conn[c].dstNuNo == h) ni++;
                    if (net.conn[c].srcNuNo == h) no++;
                }
                // Step 9: a 1-input sq neuron (any number of outputs) is TRIED as a merge; the gate decides
                if ((ni == 1 && no == 1) || (f == 7 && ni == 1 && no >= 1)) list.Add(h);
            }
            return list;
        }

        //**********************************************************
        private void Log(string kind, int size, int cB, int cA, int nB, int nA,
                         double cand, double meanD, double tol, int cycles, bool ok)
        {
            double refMean = Mean(refLoss);
            WriteLog(string.Format(CultureInfo.InvariantCulture,
                "{0},{1},{2},{3},{4},{5},{6},{7:G6},{8:G6},{9:G6},{10:G6},{11},{12}",
                attempts, kind, size, cB, cA, nB, nA, refMean, cand, meanD, tol, cycles, ok ? 1 : 0));
            if (AttemptLogged != null)
                AttemptLogged(attempts, size, cB, cA, refMean, double.IsNaN(cand) ? refMean : cand, ok, cycles);
            Report(string.Format(CultureInfo.InvariantCulture,
                "attempt {0}: {1} x{2} {3}  conns {4}  neurons {5}  accepted {6}",
                attempts, kind, size, ok ? "ACCEPTED" : "rejected", net.maxConnections, net.maxNeurons, accepted));
        }

        private void WriteHeader()
        {
            if (headerWritten) return;
            WriteLog("attempt,kind,size,conns_before,conns_after,neurons_before,neurons_after,ref_loss,cand_loss,mean_diff,tolerance,retrain_cycles,accepted");
            headerWritten = true;
        }

        private void Report(string s)
        {
            if (Progress != null) Progress(s);
        }

        private void WriteLog(string line)
        {
            for (int i = 0; i < 5; i++)
            {
                try
                {
                    using (StreamWriter sw = new StreamWriter(logPath, true, Encoding.UTF8)) sw.WriteLine(line);
                    return;
                }
                catch (IOException) { System.Threading.Thread.Sleep(50); }
            }
        }
    }
}
