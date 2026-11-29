using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using System.IO;
using System.Collections;
using VnnBp.Properties;

namespace VnnBp
{
    public enum FunType { NIL, YX, EXP1, EXP2 };
    public enum EditType { VIEW, DRAG, FUN, DEL };

    public partial class TrainThisNet : Form
    {
        //*********************************************************
        Random rnd = new Random(DateTime.Now.Millisecond);
        public VnnBpLib.VnnBpProj proj;
        public VnnBpDemo demo;
        ImageIO imageio;
        public double[][] inData;
        public double[][] outData;
        VnnBpLib.DatasetSplit dataSplit;
        VnnBpLib.ResearchLogger researchLogger;
        // Hsm 24112026 (Step 1): full copy of the net taken before each Prune press, so right-click undo
        // works even after neurons/connections were compacted away.
        VnnBpLib.NetworkSnapshot prePruneSnapshot = null;
        // Hsm 24112026 (Step 2): prune WHILE training. Prune box: "early" [fraction], "noise" [level], or both.
        bool tpEarly = false, tpNoiseMode = false;
        double tpEarlyFrac = 0.10;      // early: first prune when val loss <= 10% of the loss at Train start
        double tpNoiseLevel = 0.05;     // noise: UpdateNet(noise) adds a value in [-10*noise, +10*noise]
        double tpInitLoss = -1, tpBest = double.MaxValue, tpLastTriggerLoss = double.MaxValue;
        int tpChecksSinceBest = 0, tpFailedAtPlateau = 0, tpSteps = 0;
        bool tpStarted = false;
        int tpConnStart = 0, tpNeuStart = 0;
        VnnBpLib.AutoPruner tpPruner = null;
        const int TpPlateauChecks = 20;  // 20 checks x 10 ticks without a 1% gain = levelled off
        const int TpStepBudget = 20;     // cut attempts per pruning step
        int trainEpochCounter;
        const int DataRandomSeed = 42;
        bool useCorrectedMath = true; // comparison mode: true=corrected, false=legacy name path
        double minErr = double.MaxValue;
        double[] errbuf;
        double errMx = 1;
        double errAvgLmt = 1;
        int ptr = 0;
        int zm = 1;
        int pz = 0;
        int thisNet = -1;
        long count = 0;
        // Hsm 24112026 (Step 0): weight enlargement OFF by default. Multiplying all weights by 1.01 every
        // epoch saturates the sigmoids; then removing any connection breaks the large-weight cancellation,
        // the output sigmoid saturates and retraining cannot recover (prune attempts all fail, loss ~0.24).
        // Set EnlargeGainStart = 1.01 to restore the old behaviour.
        const double EnlargeGainStart = 1.00;
        double enlrg = EnlargeGainStart;
        int pronCount = 0;
        double pruneMin = 0;
        int bakno;
        string workPath = "";
        //*********************************************************
        public TrainThisNet()
        {
            InitializeComponent();
        }
        //*********************************************************
        private void TrainThisNet_Shown(object sender, EventArgs e)
        {
            thisNet = proj.selNet;
//Hsm21072023            LoadData(false);
            int netno = proj.selNet + 1;//proj.selNet is zero-index
            lblNetNum.Text = netno.ToString();
            lblNetNm.Text = proj.vnnnet[proj.selNet].netName;
            errbuf = new double[pictureBox1.Width];
            PlotError();
            imageio = new ImageIO();
            imageio.proj = proj;
            lblNuMx.Text = proj.vnnnet[thisNet].maxNeurons.ToString();
            lblConMx.Text = proj.vnnnet[thisNet].maxConnections.ToString();
            panel2.Refresh();
            this.Location = proj.vnnnet[proj.selNet].pos;
            tsComboNu.Items.Clear();
            tsComboNu.Items.Add("Nu View.");
            tsComboNu.Items.Add("Nu Drag");
            tsComboNu.Items.Add("Nu Fun.");
            tsComboNu.Items.Add("Nu Del.");
            tsComboNu.SelectedIndex = 0;
            tsComboNuFun.Items.Clear();//"nil", "y=x", "exp+", "exp+-", "sqrt"
            tsComboNuFun.Items.Add("nil");
            tsComboNuFun.Items.Add("y=x");
            tsComboNuFun.Items.Add("exp+");
            tsComboNuFun.Items.Add("exp+-");
            tsComboNuFun.Items.Add("sqrt");
            tsComboNuFun.SelectedIndex =  0;
            tsComboNuFun.Visible = false;

            InitializeNeuronsPosition2();
            PlotNetAll();

        }
        //*********************************************************
        private void PlotError()
        {
            Bitmap bm = new Bitmap(pictureBox1.Width, pictureBox1.Height);
            Graphics g = Graphics.FromImage(bm);
            g.Clear(Color.Black);
            double ky = 0.95 * bm.Height / errMx;
            //for (int x = 1; x < bm.Width-1; x++)
            for (int x = 1; x < ptr; x++)
            {
                int y1 = (int)(ky * errbuf[x - 1]);
                int y2 = (int)(ky * errbuf[x]);
                g.DrawLine(Pens.Yellow, x - 1, y1, x, y2);
            }
            g.Dispose();
            bm.RotateFlip(RotateFlipType.RotateNoneFlipY);
            pictureBox1.Image = bm;
        }
        //*********************************************************
        private void LoadData(bool tst)
        {
            //string fol1 = Directory.GetParent(proj.projFileName).Parent.FullName + @"\Data";
            string fol1 = "";
            string tngFlNm = fol1 + @"\TngDt" + thisNet.ToString().PadLeft(3, '0') + ".csv";
            string tstFlNm = fol1 + @"\TstDt" + thisNet.ToString().PadLeft(3, '0') + ".csv";
            string flnm = "";
            if (tst)
                flnm = tstFlNm;
            else flnm = tngFlNm;
            if (!File.Exists(flnm))
            {
                MessageBox.Show("No training file exists");
                //this.Hide();
                return;
            }
            ArrayList al = new ArrayList();
            StreamReader sr1 = new StreamReader(flnm);
            for (; ; )
            {
                string ln = sr1.ReadLine();
                if (ln == null)
                    break;
                al.Add(ln);
            }
            sr1.Close();
            if (al.Count <= 0)
            {
                MessageBox.Show("No training data exists");
                this.Hide();
                return;
            }
            inData = new double[al.Count - 1][];
            outData = new double[al.Count - 1][];
            string[] wrds = al[0].ToString().Split(',');
            int maxIn = 0;
            int maxOut = 0;
            for (int i = 0; i < wrds.Length; i++)
            {
                if (wrds[i].Contains("DI"))
                {
                    maxIn++;
                }
                if (wrds[i].Contains("DO"))
                {
                    maxOut++;
                }
            }
            for (int i = 0; i < inData.Length; i++)
            {
                inData[i] = new double[maxIn];
                outData[i] = new double[maxOut];
                string[] wrds2 = al[i + 1].ToString().Split(',');
                for (int j = 0; j < maxIn; j++)
                {
                    inData[i][j] = double.Parse(wrds2[j + 1]);
                }
                for (int j = 0; j < maxOut; j++)
                {
                    outData[i][j] = double.Parse(wrds2[j + 1 + maxIn]);
                }
            }
            errAvgLmt = maxOut / 2.0;
            PrepareDatasetSplit();
        }

        /// <summary>
        /// Build 70/15/15 stratified split after data is loaded into inData/outData.
        /// Call from external loaders (NewData / VnnBpDemo) via EnsureDatasetSplit().
        /// </summary>
        public void EnsureDatasetSplit()
        {
            PrepareDatasetSplit();
        }

        private void PrepareDatasetSplit()
        {
            if (inData == null || outData == null || inData.Length == 0)
            {
                dataSplit = null;
                return;
            }
            dataSplit = VnnBpLib.DatasetSplit.CreateDefault(inData, outData, DataRandomSeed);
            if (researchLogger == null)
            {
                string logDir = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs");
                researchLogger = new VnnBpLib.ResearchLogger(logDir);
            }
            trainEpochCounter = 0;
        }

        private double[][] ActiveTrainIn()
        {
            return (dataSplit != null) ? dataSplit.TrainIn : inData;
        }

        private double[][] ActiveTrainOut()
        {
            return (dataSplit != null) ? dataSplit.TrainOut : outData;
        }

        private double[][] ActiveValIn()
        {
            return (dataSplit != null) ? dataSplit.ValIn : inData;
        }

        private double[][] ActiveValOut()
        {
            return (dataSplit != null) ? dataSplit.ValOut : outData;
        }

        private double[][] ActiveTestIn()
        {
            return (dataSplit != null) ? dataSplit.TestIn : inData;
        }

        private double[][] ActiveTestOut()
        {
            return (dataSplit != null) ? dataSplit.TestOut : outData;
        }

        //*********************************************************
        private void btnExit_Click(object sender, EventArgs e)
        {
            btnTrainStop.Text = "Train";
            timer1.Stop();
            this.Hide();
        }
        //*********************************************************
        private void btnTrainStop_Click(object sender, EventArgs e)
        {
             if (btnTrainStop.Text == "Train")
            {
                if (inData == null)
                {
                    MessageBox.Show("Load Data");
                    this.Hide();
                    return;
                }
                EnsureDatasetSplit();
                panel2.Visible = true;
                //panel1.Visible = false;
                //LoadData(false); //Hsm 25072023
                minErr = double.MaxValue;
                trainEpochCounter = 0;
                ResetTrainPrune(); //Hsm 24112026 (Step 2)
                btnTrainStop.Text = "Stop";
                timer1.Interval = 10;
                timer1.Start();
            }
            else
            {
                btnTrainStop.Text = "Train";
                timer1.Stop();
            }
        }
        //*********************************************************
        private void TestCompleteSet()
        {
            btnTrainStop.Text = "Train";
            timer1.Stop();
            EnsureDatasetSplit();
            VnnBpLib.VnnBpNet net = proj.vnnnet[thisNet];
            double[][] teIn = ActiveTestIn();
            double[][] teOut = ActiveTestOut();
            if (teIn == null || teIn.Length == 0)
                return;

            // Hold out test set — never used for pruning decisions
            VnnBpLib.EvaluationResult ev = net.Evaluate(teIn, teOut);
            lblErr.Text = (ev.Accuracy * 100.0).ToString("F4");
            lblIntErr.Text = (ev.FalsePositive + ev.FalseNegative).ToString();
            System.Diagnostics.Debug.WriteLine(string.Format(
                "TEST acc={0:F4} loss={1:G6} TP={2} TN={3} FP={4} FN={5}",
                ev.Accuracy, ev.Loss, ev.TruePositive, ev.TrueNegative, ev.FalsePositive, ev.FalseNegative));
        }
        //*********************************************************
        private void timer1_Tick(object sender, EventArgs e)
        {
            if (thisNet < 0)
            {
                btnTrainStop.Text = "Train";
                timer1.Stop();
            }
            if (dataSplit == null)
                EnsureDatasetSplit();

            double[][] trIn = ActiveTrainIn();
            double[][] trOut = ActiveTrainOut();
            if (trIn == null || trIn.Length == 0)
                return;

            VnnBpLib.VnnBpNet net = proj.vnnnet[thisNet];
            double etaNow = net.eta;
            VnnBpLib.TrainingOptions opt = new VnnBpLib.TrainingOptions();
            opt.LearningRate = etaNow;
            opt.RandomSeed = DataRandomSeed + trainEpochCounter;
            opt.ShuffleEachEpoch = true;
            opt.LossType = net.lossType;

            // Train on training split only (one partial epoch of up to 10k samples)
            int cnMx = Math.Min(10000, trIn.Length);
            double error = 0;
            int intError = 0;
            int tpPos = 0;
            Random epochRnd = new Random(opt.RandomSeed);
            for (int n = 0; n < cnMx; n++)
            {
                int rn = epochRnd.Next(trIn.Length);
                for (int i = 0; i < net.maxInputs; i++)
                    net.inputs[i].value = trIn[rn][i];
                for (int i = 0; i < net.maxOutputs; i++)
                {
                    net.outputs[i].value = trOut[rn][i];
                    if (trOut[rn][i] > 0.5) tpPos++;
                }
                if (net.TrainNoise > 0) net.UpdateNet(net.TrainNoise); //Hsm 24112026 (Step 2, noise mode)
                else net.UpdateNet();
                if (useCorrectedMath)
                    error += net.ReinforceConnections();
                else
                    error += net.ReinforceConnections_Legacy();
                intError += net.intErr;
            }
            net.EnlargeConnectionsWgt(enlrg);
            if (enlrg > 1.00)
            {
                if ((minErr * 1.25) < error)
                    enlrg = 1.00;
                if (intError == 0)
                    enlrg = 1.00;
            }
            int outMx = net.outputs.Length;
            float errorP = (float)(error * 100f / (cnMx * outMx));
            double dt2 = Math.Round(errorP, 4);
            double dt = Math.Round(error, 4);
            // Normalized fit score (legacy display) — not classification accuracy
            lblErr.Text = (100f - dt2).ToString();

            if (minErr > dt2)
            {
                minErr = dt2;
                net.lastErr = minErr;
            }
            if (errMx < dt)
                errMx = dt;
            lblMinErr.Text = (100f - minErr).ToString();
            lblIntErr.Text = intError.ToString();

            trainEpochCounter++;
            if (trainEpochCounter % 10 == 0 && TrainPruneCheck()) //Hsm 24112026 (Step 2)
                return;
            // Validation metrics + research log every 10 ticks (avoid slowing training)
            if (researchLogger != null && (trainEpochCounter % 10 == 0))
            {
                VnnBpLib.EvaluationResult valEv = net.Evaluate(ActiveValIn(), ActiveValOut());
                VnnBpLib.EvaluationResult trEv = net.Evaluate(
                    SliceFirst(trIn, Math.Min(trIn.Length, 500)),
                    SliceFirst(trOut, Math.Min(trOut.Length, 500)));
                researchLogger.LogTrainingEpoch(
                    trainEpochCounter,
                    trEv.Loss,
                    valEv.Loss,
                    trEv.Accuracy,
                    valEv.Accuracy,
                    net.maxNeurons,
                    net.maxConnections,
                    etaNow,
                    DataRandomSeed);
            }

            pz++;
            if (pz >= zm)
            {
                PlotError();
                errbuf[ptr] = error;
                pz = 0;
                ptr++;
                if (ptr >= errbuf.Length)
                {
                    for (int i = 0; i < errbuf.Length; i += 2)
                    {
                        errbuf[i / 2] = (errbuf[i] + errbuf[i + 1]) / 2;
                        errbuf[i] = errbuf[i + 1] = 0;
                    }
                    ptr = ptr / 2;
                    zm *= 2;
                }
            }
            lblCount.Text = count.ToString();
            //.............................................
            /*
            if (conChngd == true)
            {
                countTmp++;
                if (countTmp >= 50)
                {
                    if (proj.vnnnet[thisNet].lastErr <= minErr)
                    {
                        proj.vnnnet[thisNet].RestoreOriginalWeights();
                        // MessageBox.Show("error no change");
                    }
                    else
                    {
                        lblCount.Text = "****** Good Change **********";
                        //MessageBox.Show("error reduced");
                        conChngd = false;
                    }
                    countTmp = 0;
                }
            }
            if (conChngd == false)
            {

                if (proj.vnnnet[thisNet].lastErr == minErr)
                {
                    countTmp++;
                }
                proj.vnnnet[thisNet].lastErr = minErr;
                if (countTmp >= 50)
                {
                    //lblCount.Text = ">>>>>>>>>>>>>>>>>>>>>>>";
                    proj.vnnnet[thisNet].lastErr = minErr;
                    proj.vnnnet[thisNet].SaveThisWeights();
                    proj.vnnnet[thisNet].SetRandomWeights(0.01);//10% weights changed at random
                    conChngd = true;
                    countTmp = 0;
                }
            }
           // countTmp++;
           */
            //.............................................
            count += 1;
        }
        //*********************************************************
        private void btnRand_Click(object sender, EventArgs e)
        {
            proj.vnnnet[thisNet].SetRandomWeights();
            minErr = double.MaxValue;
            proj.vnnnet[thisNet].lastErr = double.MaxValue;
            errMx = 0;
            ptr = 0;
            zm = 1;
            enlrg = EnlargeGainStart; //Hsm 24112026: was 1.01
            count = 0;
            InitializeNeuronsPosition2();
            PlotNetAll();
        }
        //*********************************************************
        private void btnEta_Click(object sender, EventArgs e)
        {
            double eta = double.Parse(txbxEta.Text);
            proj.vnnnet[thisNet].eta = eta;
            proj.vnnnet[thisNet].etab = eta;
        }
        //*********************************************************
        private void pictureBox1_Click(object sender, EventArgs e)
        {
            proj.selNet = (short)thisNet;
            //demo.PlotNetAll();
            //demo.HighlightNet(proj.selNet);
        }
        //*********************************************************
        private void btnPrune_Click(object sender, EventArgs e)
        {
            //PruneNet();
            //FixNeuronConnSize();
            //minErr = double.MaxValue;
            //proj.vnnnet[thisNet].SaveThisWeights();
            //int smax1 = 10000;
            //double error1 = get_total_error(smax1);
            //double error2 = get_total_error(smax1);
            //proj.vnnnet[proj.selNet].remove_connections(0);
            //double error3 = get_total_error(smax1);
            //proj.vnnnet[thisNet].SetRandomWeights();
            //proj.vnnnet[thisNet].RestoreOriginalWeights();
            //return;
        }
        //*********************************************************
        private void btnPrune_MouseDown(object sender, MouseEventArgs e)
        {
            panel2.Visible = true;
            //panel1.Visible = false;
            lblNuMx.Text = proj.vnnnet[thisNet].maxNeurons.ToString();
            lblConMx.Text = proj.vnnnet[thisNet].maxConnections.ToString();
            panel2.Refresh();
            if (e.Button == MouseButtons.Left)
            {
                prePruneSnapshot = proj.vnnnet[thisNet].CreateCompleteSnapshot(); //Hsm 24112026
                proj.vnnnet[thisNet].SavePrePrineWeights();
                PruneNet();
                FixNeuronConnSize();
                minErr = double.MaxValue;
            }
            if (e.Button == MouseButtons.Right)
            {
                // Undo prune: restore pre-prune snapshot
                if (prePruneSnapshot != null) //Hsm 24112026: exact undo of the last Prune press
                {
                    proj.vnnnet[thisNet].RestoreCompleteSnapshot(prePruneSnapshot);
                    FixNeuronConnSize();
                    proj.vnnnet[thisNet].UpdateNuLayers();
                }
                else
                    proj.vnnnet[thisNet].RestorePrePrineWeights();
            }
            lblNuMx.Text = proj.vnnnet[thisNet].maxNeurons.ToString();
            lblConMx.Text = proj.vnnnet[thisNet].maxConnections.ToString();
            panel2.Refresh();
            PlotNetAll();
            demo.pbxNetVw.Image = pictureBox2.Image;            
        }
        //*********************************************************
        private void PruneNet()
        {
            // Hsm 24112026 (Step 1): Prune box = "auto" -> automatic feedback-gated pruning (no threshold).
            // Any number keeps the classic prune below exactly as before.
            if (txbxPrun.Text.Trim().Equals("auto", StringComparison.OrdinalIgnoreCase))
            {
                RunAutoPrune();
                return;
            }
            // Hsm 29112026 (Step 8): Prune box "exp40 [options]" starts the batch experiment in its own
            // console window (this window stays free); results go to Results\Exp40_MixedTypes\<time>\.
            string pbx = txbxPrun.Text.Trim();
            if (pbx.StartsWith("exp40", StringComparison.OrdinalIgnoreCase))
            {
                string opts = pbx.Substring(5).Trim();
                System.Diagnostics.Process.Start(Application.ExecutablePath, "--exp40 " + opts);
                MessageBox.Show("Experiment 40 started in its own window.\r\nResults: Results\\Exp40_MixedTypes\\<date_time>\\",
                    "Exp40");
                return;
            }
            if (ParseTrainPruneMode()) // "early"/"noise": a Prune* press runs one paired step now
            {
                int got = RunTrainPruneStep("manual");
                MessageBox.Show("Paired prune step: " + got + " cut(s) accepted.\r\nConnections: " +
                    proj.vnnnet[thisNet].maxConnections + "   Neurons: " + proj.vnnnet[thisNet].maxNeurons,
                    "Prune step");
                return;
            }
            // Intended algorithm:
            // snapshot → remove connections → cleanup neurons → topology check →
            // 10k sample retrain → pure validation → accept or full restore.
            // Tolerance is vs ORIGINAL dense validation loss (not last accepted).
            EnsureDatasetSplit();
            VnnBpLib.VnnBpNet net = proj.vnnnet[thisNet];
            if (net.conn != null)
                net.maxConnections = Math.Min(net.maxConnections, net.conn.Length);

            if (researchLogger == null)
                researchLogger = new VnnBpLib.ResearchLogger(
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs"));

            double originalBaselineLoss = get_validation_loss();
            double allowedLoss = CalculateAllowedPruningLoss(
                originalBaselineLoss, double.Parse(txbxPrun.Text));

            VnnBpLib.PruningOptions pruneOpt = new VnnBpLib.PruningOptions();
            pruneOpt.FineTuneAfterPruning = true;
            pruneOpt.FineTuneEpochs = 10000; // sample cycles

            int batchSize = Math.Max(1, net.maxConnections / 2);
            int attempts = 0;
            int acceptedCount = 0;
            System.Text.StringBuilder uiLog = new System.Text.StringBuilder();

            while (batchSize >= 1 && attempts < 100)
            {
                attempts++;
                int triedBatch = batchSize;
                int neuronsBefore = net.maxNeurons;
                int connectionsBefore = net.maxConnections;

                VnnBpLib.NetworkSnapshot snapshot = net.CreateCompleteSnapshot();

                net.remove_connections(triedBatch);
                net.CleanupTopologyAfterPruning();

                VnnBpLib.NetworkValidationResult topologyResult = net.ValidateTopology();
                if (!topologyResult.IsValid)
                {
                    net.RestoreCompleteSnapshot(snapshot);
                    batchSize = Math.Max(1, triedBatch / 2);
                    if (triedBatch == 1) batchSize = 0;
                    researchLogger.LogPruningAttempt(
                        attempts, triedBatch, connectionsBefore, net.maxConnections,
                        originalBaselineLoss, originalBaselineLoss, false, 0);
                    continue;
                }

                VnnBpLib.TrainingOptions fineTuneOptions = new VnnBpLib.TrainingOptions();
                fineTuneOptions.LearningRate = net.eta;
                fineTuneOptions.RandomSeed = DataRandomSeed + attempts;
                fineTuneOptions.ShuffleEachEpoch = true;
                fineTuneOptions.LossType = net.lossType;

                VnnBpLib.TrainingResult ft = net.FineTuneSampleCycles(
                    ActiveTrainIn(),
                    ActiveTrainOut(),
                    pruneOpt.FineTuneEpochs,
                    fineTuneOptions);

                double retrainedValidationLoss = get_validation_loss();
                bool topologyReduced =
                    net.maxConnections < connectionsBefore ||
                    net.maxNeurons < neuronsBefore;
                bool accepted =
                    topologyReduced &&
                    retrainedValidationLoss <= allowedLoss;

                if (accepted)
                {
                    acceptedCount++;
                    // Keep same batch size; continue from accepted topology.
                    // Tolerance remains vs original dense baseline.
                }
                else
                {
                    net.RestoreCompleteSnapshot(snapshot);
                    batchSize = triedBatch / 2;
                }

                researchLogger.LogPruningAttempt(
                    attempts, triedBatch, connectionsBefore, net.maxConnections,
                    originalBaselineLoss, retrainedValidationLoss, accepted,
                    ft.EpochsCompleted);

                string line = string.Format(
                    System.Globalization.CultureInfo.InvariantCulture,
                    "Pruning attempt {0}: connections {1}->{2}, neurons {3}->{4}, " +
                    "retrained {5} cycles, val loss {6:G4}->{7:G4}, allowed {8:G4}, {9}",
                    attempts, connectionsBefore, net.maxConnections,
                    neuronsBefore, net.maxNeurons,
                    ft.EpochsCompleted,
                    originalBaselineLoss, retrainedValidationLoss, allowedLoss,
                    accepted ? "ACCEPTED" : "REJECTED");
                uiLog.AppendLine(line);
                System.Diagnostics.Debug.WriteLine(line);
                if (lblConMx != null) lblConMx.Text = net.maxConnections.ToString();
                if (lblNuMx != null) lblNuMx.Text = net.maxNeurons.ToString();
            }

            net.CleanupTopologyAfterPruning();
            net.ValidateTopology();
            researchLogger.ExportFinalNetwork(net);

            if (uiLog.Length > 0)
            {
                // Concise summary for the operator
                MessageBox.Show(
                    "Pruning finished.\r\nAccepted attempts: " + acceptedCount +
                    "\r\nNeurons: " + net.maxNeurons +
                    "\r\nConnections: " + net.maxConnections +
                    "\r\nDense val loss: " + originalBaselineLoss.ToString("G4") +
                    "\r\nFinal val loss: " + get_validation_loss().ToString("G4") +
                    "\r\nAllowed: " + allowedLoss.ToString("G4") +
                    "\r\n(10k = sample updates, not full epochs)",
                    "Prune / Retrain");
            }
        }

        //*********************************************************
        // Hsm 24112026 (Step 2): prune while training.
        //   early [f] : first pruning step when val loss <= f x (loss at Train start), default f = 0.10;
        //               again each time the loss falls another 30%, and whenever learning levels off.
        //   noise [n] : train with neuron noise n (default 0.05) so the error cannot sink to ~0;
        //               a pruning step every time learning levels off.
        // Each step compares every cut with an uncut twin trained the same way (AutoPruner.PruneStepPaired).
        // After 3 steps at a plateau with no accepted cut, training stops and the result is shown.
        private bool ParseTrainPruneMode()
        {
            string t = txbxPrun.Text.Trim().ToLowerInvariant();
            string[] tok = t.Split(new char[] { ' ', ',', ';' }, StringSplitOptions.RemoveEmptyEntries);
            bool early = false, noise = false;
            double frac = 0.10, lvl = 0.05;
            for (int i = 0; i < tok.Length; i++)
            {
                double v;
                bool hasNum = i + 1 < tok.Length && double.TryParse(tok[i + 1],
                    System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v);
                if (tok[i] == "early")
                {
                    early = true;
                    if (hasNum && double.TryParse(tok[i + 1], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out v) && v > 0 && v < 1) { frac = v; i++; }
                }
                else if (tok[i] == "noise")
                {
                    noise = true;
                    if (hasNum && double.TryParse(tok[i + 1], System.Globalization.NumberStyles.Float,
                        System.Globalization.CultureInfo.InvariantCulture, out v) && v >= 0) { lvl = v; i++; }
                }
            }
            tpEarly = early; tpNoiseMode = noise; tpEarlyFrac = frac; tpNoiseLevel = lvl;
            return early || noise;
        }

        private void ResetTrainPrune()
        {
            tpInitLoss = -1; tpBest = double.MaxValue; tpLastTriggerLoss = double.MaxValue;
            tpChecksSinceBest = 0; tpFailedAtPlateau = 0; tpSteps = 0; tpStarted = false;
            tpPruner = null;
            VnnBpLib.VnnBpNet net = proj.vnnnet[thisNet];
            tpConnStart = net.maxConnections; tpNeuStart = net.maxNeurons;
            if (ParseTrainPruneMode())
            {
                net.TrainNoise = tpNoiseMode ? tpNoiseLevel : 0;
                tpInitLoss = get_validation_loss();
                tpBest = tpInitLoss;
            }
            else
                net.TrainNoise = 0;
        }

        // Called every 10 training ticks. Returns true if training was stopped.
        private bool TrainPruneCheck()
        {
            VnnBpLib.VnnBpNet net = proj.vnnnet[thisNet];
            if (!ParseTrainPruneMode()) { net.TrainNoise = 0; return false; }
            net.TrainNoise = tpNoiseMode ? tpNoiseLevel : 0;
            double vl = get_validation_loss();
            if (tpInitLoss < 0) { tpInitLoss = vl; tpBest = vl; return false; }
            if (vl < tpBest * 0.99) { tpBest = vl; tpChecksSinceBest = 0; }
            else tpChecksSinceBest++;
            bool plateau = tpChecksSinceBest >= TpPlateauChecks;

            bool trigger = plateau;                       // levelled off: always a good moment
            if (tpEarly)
            {
                if (!tpStarted) trigger |= vl <= tpEarlyFrac * tpInitLoss;
                else trigger |= vl <= 0.7 * tpLastTriggerLoss;
            }
            if (!trigger) return false;

            timer1.Stop();
            tpStarted = true;
            int got = RunTrainPruneStep(tpNoiseMode ? "noise" : "early");
            tpLastTriggerLoss = get_validation_loss();
            tpBest = tpLastTriggerLoss;
            tpChecksSinceBest = 0;
            if (got > 0) tpFailedAtPlateau = 0;
            else if (plateau) tpFailedAtPlateau++;

            if (tpFailedAtPlateau >= 3)
            {
                btnTrainStop.Text = "Train";
                net.TrainNoise = 0;
                researchLogger.ExportFinalNetwork(net);
                string eq = net.ExportEquation();
                if (eq.Length > 1500) eq = eq.Substring(0, 1500) + "\r\n...";
                MessageBox.Show(
                    "Prune-while-training finished (3 steps at a plateau without an accepted cut)." +
                    "\r\nMode: " + txbxPrun.Text.Trim() + "   steps: " + tpSteps +
                    "   attempts: " + tpPruner.TotalAttempts + "   accepted: " + tpPruner.TotalAccepted +
                    "\r\nConnections: " + tpConnStart + " -> " + net.maxConnections +
                    "\r\nNeurons: " + tpNeuStart + " -> " + net.maxNeurons +
                    "\r\nVal loss (noise-free): " + get_validation_loss().ToString("G4") +
                    "\r\n(right-click Prune* does NOT undo this; Rand restarts)" +
                    "\r\n\r\n" + eq +
                    "\r\nLog: " + Path.Combine(researchLogger.Folder, "auto_prune_log.csv"),
                    "Prune while training");
                return true;
            }
            timer1.Start();
            return false;
        }

        private int RunTrainPruneStep(string tag)
        {
            EnsureDatasetSplit();
            VnnBpLib.VnnBpNet net = proj.vnnnet[thisNet];
            if (net.conn != null)
                net.maxConnections = Math.Min(net.maxConnections, net.conn.Length);
            if (researchLogger == null)
                researchLogger = new VnnBpLib.ResearchLogger(
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs"));
            if (tpPruner == null)
            {
                VnnBpLib.AutoPruneSettings st = new VnnBpLib.AutoPruneSettings();
                st.Seed = DataRandomSeed;
                tpPruner = new VnnBpLib.AutoPruner(net, ActiveTrainIn(), ActiveTrainOut(),
                    ActiveValIn(), ActiveValOut(), st, researchLogger.Folder);
                tpPruner.AttemptLogged = delegate (int a, int b, int cB, int cA, double lB, double lA, bool ok, int cyc)
                {
                    researchLogger.LogPruningAttempt(a, b, cB, cA, lB, lA, ok, cyc);
                };
            }
            string oldTitle = this.Text;
            tpPruner.Progress = delegate (string msg)
            {
                this.Text = "TrainNet- " + tag + " prune step " + (tpSteps + 1) + ": " + msg;
                if (lblConMx != null) { lblConMx.Text = net.maxConnections.ToString(); lblConMx.Refresh(); }
                if (lblNuMx != null) { lblNuMx.Text = net.maxNeurons.ToString(); lblNuMx.Refresh(); }
            };
            Cursor oldCursor = this.Cursor;
            this.Cursor = Cursors.WaitCursor;
            int got = 0;
            try
            {
                got = tpPruner.PruneStepPaired(TpStepBudget, tag);
            }
            finally
            {
                this.Cursor = oldCursor;
                this.Text = oldTitle;
            }
            tpSteps++;
            FixNeuronConnSize();
            minErr = double.MaxValue;
            if (lblConMx != null) lblConMx.Text = net.maxConnections.ToString();
            if (lblNuMx != null) lblNuMx.Text = net.maxNeurons.ToString();
            panel2.Refresh();
            PlotNetAll();
            if (demo != null) demo.pbxNetVw.Image = pictureBox2.Image;
            researchLogger.ExportFinalNetwork(net);
            return got;
        }

        //*********************************************************
        // Hsm 24112026 (Step 1): one press prunes as far as the validation data allows.
        // See NnBpLib\PruneGate.cs for the method; every attempt goes to logs\auto_prune_log.csv
        // (and, in the old format, to logs\pruning_history.csv).
        // Hsm 29112026 (Step 6): limits for the repeated rounds of one Prune* press in "auto" mode.
        const int AutoPruneMaxRounds = 10;
        const double AutoPruneDriftLimit = 3.0;
        private void RunAutoPrune()
        {
            EnsureDatasetSplit();
            VnnBpLib.VnnBpNet net = proj.vnnnet[thisNet];
            if (net.conn != null)
                net.maxConnections = Math.Min(net.maxConnections, net.conn.Length);
            if (researchLogger == null)
                researchLogger = new VnnBpLib.ResearchLogger(
                    Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "logs"));

            bool wasTraining = timer1.Enabled;
            timer1.Stop();                       // no training ticks while pruning
            string oldTitle = this.Text;
            Cursor oldCursor = this.Cursor;
            this.Cursor = Cursors.WaitCursor;

            VnnBpLib.AutoPruneSettings st = new VnnBpLib.AutoPruneSettings();
            st.Seed = DataRandomSeed;
            VnnBpLib.AutoPruner pruner = new VnnBpLib.AutoPruner(
                net, ActiveTrainIn(), ActiveTrainOut(), ActiveValIn(), ActiveValOut(),
                st, researchLogger.Folder);
            pruner.Progress = delegate (string msg)
            {
                this.Text = "TrainNet- auto prune: " + msg;
                if (lblConMx != null) { lblConMx.Text = net.maxConnections.ToString(); lblConMx.Refresh(); }
                if (lblNuMx != null) { lblNuMx.Text = net.maxNeurons.ToString(); lblNuMx.Refresh(); }
            };
            pruner.AttemptLogged = delegate (int a, int b, int cB, int cA, double lB, double lA, bool ok, int cyc)
            {
                researchLogger.LogPruningAttempt(a, b, cB, cA, lB, lA, ok, cyc);
            };

            // Hsm 29112026 (Step 6): ONE press runs auto-prune rounds until a round removes nothing.
            // Each round re-measures the reference and noise on the current net (as a second press did before).
            // Safety: at most AutoPruneMaxRounds rounds, and stop if the reference loss has grown above
            // AutoPruneDriftLimit x the reference of the first round.
            VnnBpLib.AutoPruneResult r = null;
            VnnBpLib.AutoPruneResult first = null;
            int rounds = 0, totAttempts = 0, totAccepted = 0;
            string roundStop = "";
            try
            {
                for (rounds = 1; rounds <= AutoPruneMaxRounds; rounds++)
                {
                    VnnBpLib.AutoPruner pr = rounds == 1 ? pruner : new VnnBpLib.AutoPruner(
                        net, ActiveTrainIn(), ActiveTrainOut(), ActiveValIn(), ActiveValOut(),
                        st, researchLogger.Folder);
                    pr.Progress = pruner.Progress;
                    pr.AttemptLogged = pruner.AttemptLogged;
                    r = pr.Run();
                    if (first == null) first = r;
                    totAttempts += r.Attempts;
                    totAccepted += r.Accepted;
                    if (r.StopReason.StartsWith("refused"))          //Hsm 29112026 Step 7
                    {
                        roundStop = r.StopReason;
                        break;
                    }
                    if (r.Accepted == 0)
                    {
                        roundStop = "converged: round " + rounds + " removed nothing";
                        break;
                    }
                    if (first.ReferenceLoss > 0 &&
                        (r.ReferenceLoss > AutoPruneDriftLimit * first.ReferenceLoss ||
                         r.FinalLoss > AutoPruneDriftLimit * first.ReferenceLoss))   //Step 7: also within a round
                    {
                        roundStop = "stopped: loss grew above " + AutoPruneDriftLimit + "x the first reference";
                        break;
                    }
                    if (rounds == AutoPruneMaxRounds)
                        roundStop = "stopped: " + AutoPruneMaxRounds + " rounds";
                }
                if (rounds > AutoPruneMaxRounds) rounds = AutoPruneMaxRounds;
            }
            finally
            {
                this.Cursor = oldCursor;
                this.Text = oldTitle;
            }
            if (first != null && r != null)
            {
                r.ConnectionsBefore = first.ConnectionsBefore;
                r.NeuronsBefore = first.NeuronsBefore;
                r.StartLoss = first.StartLoss;
                r.Attempts = totAttempts;
                r.Accepted = totAccepted;
                r.StopReason = roundStop + " (" + rounds + " round" + (rounds == 1 ? "" : "s") + ")";
            }
            net.ValidateTopology();
            researchLogger.ExportFinalNetwork(net);

            string eq = net.ExportEquation();
            if (eq.Length > 1500) eq = eq.Substring(0, 1500) + "\r\n...";
            MessageBox.Show(
                "Auto prune finished (" + r.StopReason + ")." +
                "\r\nAttempts: " + r.Attempts + "   accepted: " + r.Accepted +
                "\r\nConnections: " + r.ConnectionsBefore + " -> " + r.ConnectionsAfter +
                "\r\nNeurons: " + r.NeuronsBefore + " -> " + r.NeuronsAfter +
                "\r\nVal loss: start " + r.StartLoss.ToString("G4") +
                ", reference " + r.ReferenceLoss.ToString("G4") +
                ", final " + r.FinalLoss.ToString("G4") +
                "\r\nRetrain noise level: " + r.NoiseLevel.ToString("G3") +
                "\r\n(right-click Prune* = undo)" +
                "\r\n\r\n" + eq +
                "\r\nLog: " + r.LogPath,
                "Auto Prune");

            if (wasTraining)
                timer1.Start();
        }

        private static double CalculateAllowedPruningLoss(double baselineLoss, double pruningFactor)
        {
            // UI: txbxPrun=1.1 means at most 10% greater validation loss than dense baseline.
            if (pruningFactor >= 1.0)
            {
                if (baselineLoss < 1e-12)
                    return baselineLoss + 1e-8 + (pruningFactor - 1.0) * 1e-8;
                return baselineLoss * pruningFactor;
            }
            // relativeTolerance form
            return baselineLoss * (1.0 + pruningFactor) + 1e-8;
        }
        //*********************************************************
        private void FixNeuronConnSize()
        {
            ArrayList alC = new ArrayList();
            for (int i = 0; i < proj.vnnnet[thisNet].maxConnections; i++)
            {
                alC.Add(proj.vnnnet[thisNet].conn[i]);
            }
            proj.vnnnet[thisNet].conn = new VnnBp.VnnBpLib.VnnBpConnection[proj.vnnnet[thisNet].maxConnections];
            for (int i = 0; i < proj.vnnnet[thisNet].maxConnections; i++)
            {
                proj.vnnnet[thisNet].conn[i] = (VnnBp.VnnBpLib.VnnBpConnection)alC[i];
            }
            ArrayList alN = new ArrayList();
            for (int i = 0; i < proj.vnnnet[thisNet].maxNeurons; i++)
            {
                alN.Add(proj.vnnnet[thisNet].neuron[i]);
            }
            proj.vnnnet[thisNet].neuron = new VnnBp.VnnBpLib.VnnBpNeuron[proj.vnnnet[thisNet].maxNeurons];
            for (int i = 0; i < proj.vnnnet[thisNet].maxNeurons; i++)
            {
                proj.vnnnet[thisNet].neuron[i] = (VnnBp.VnnBpLib.VnnBpNeuron)alN[i];
            }
        }
         //*********************************************************
        /// <summary>
        /// Legacy name: previously trained while measuring error. Now forwards to validation loss.
        /// </summary>
        public double get_total_error(int smax)
        {
            return get_validation_loss();
        }

        /// <summary>
        /// Pure validation-set loss for pruning decisions. Never uses the test set.
        /// </summary>
        public double get_total_error_eval()
        {
            return get_validation_loss();
        }

        public double get_total_error_eval(int smax)
        {
            return get_validation_loss();
        }

        public double get_validation_loss()
        {
            EnsureDatasetSplit();
            double[][] vIn = ActiveValIn();
            double[][] vOut = ActiveValOut();
            if (vIn == null || vIn.Length == 0)
                return double.MaxValue;
            VnnBpLib.EvaluationResult er = proj.vnnnet[thisNet].Evaluate(vIn, vOut);
            return er.Loss;
        }

        private static double[][] SliceFirst(double[][] src, int n)
        {
            if (src == null) return null;
            if (n >= src.Length) return src;
            double[][] dst = new double[n][];
            for (int i = 0; i < n; i++)
                dst[i] = src[i];
            return dst;
        }
        //*********************************************************
        public Bitmap GetOutputImage()
        {
            LoadData(true);//load test data
            Bitmap b = proj.vnnnet[thisNet].bm1;
            int w = b.Width;
            int h = b.Height;
            for (int s = 0; s < inData.Length; s++)
            {
                int rn = rnd.Next(inData.Length);
                for (int i = 0; i < proj.vnnnet[thisNet].maxInputs; i++)
                {                    proj.vnnnet[thisNet].inputs[i].value = inData[rn][i];
                }
                 proj.vnnnet[thisNet].UpdateNet();
                 int x = (int)(w * proj.vnnnet[thisNet].inputs[0].value);
                 int y = (int)(h * proj.vnnnet[thisNet].inputs[1].value);
            }
            return b;
        }
        //*********************************************
        private void btnImage_Click(object sender, EventArgs e)
        {
            if (imageio.Visible)
            {
                imageio.Hide();
            }
            else
            {
                imageio.Show();
            }
        }
        //*********************************************************
        private void btnTest_Click(object sender, EventArgs e)
        {
            //panel1.Visible = true;
            panel2.Visible = false;
            string tmp = txbxEta.Text;
            txbxEta.Text = "0";
            txbxEta.Refresh();
            proj.vnnnet[thisNet].eta = 0;
            proj.vnnnet[thisNet].etab = 0;
            //panel1.Visible = true;
            TestCompleteSet();
            txbxEta.Text = tmp;
            double eta = double.Parse(txbxEta.Text);
            proj.vnnnet[thisNet].eta = eta;
            proj.vnnnet[thisNet].etab = eta;
        }
        //*********************************************************
        private void label15_Click(object sender, EventArgs e)
        {
            if (label15.Text == "Prune")
            {
                bakno = 1;
                label15.Text = "Stop";
                pronCount = 0;
                pruneMin = double.Parse(lblMinErr.Text);
                timer2.Interval = 60000;
                timer2.Start();
            }
            else
            {
                timer2.Stop();
                label15.Text = "Prune";
            }
        }
        //*********************************************************
        private void timer2_Tick(object sender, EventArgs e)
        {
            pronCount++;
            label15.Text = "Stop" + pronCount.ToString();
            double pruneMinErr = double.Parse(lblMinErr.Text);
            if (pruneMinErr > pruneMin)
            {
                //if (proj.projFileName == null)
                //    return;
                //FileInfo fi = new FileInfo(proj.projFileName);
                //string foldernm = proj.projFileName.Replace(".npj", "");
                //string projnm = fi.Name.Replace(".npj", "");
                VnnBpLib.VnnBpLodSav ldsv = new VnnBp.VnnBpLib.VnnBpLodSav(proj);
                ldsv.SaveProjFile(proj.projFileName+bakno.ToString());
                bakno++;


                //proj.sSaveNewProjectFile(proj.projFileName);
                panel2.Visible = true;
                //panel1.Visible = false;
                lblNuMx.Text = proj.vnnnet[thisNet].maxNeurons.ToString();
                lblConMx.Text = proj.vnnnet[thisNet].maxConnections.ToString();
                panel2.Refresh();
                proj.vnnnet[thisNet].SavePrePrineWeights();
                PruneNet();
                FixNeuronConnSize();
                minErr = double.MaxValue;
                pronCount = 0;
                label15.Text = "Stop" + pronCount.ToString();
            }
            if (pronCount > 30)
            {
                timer2.Stop();
                label15.Text = "Prune";
            }
        }
        //*********************************************************
        private void TrainThisNet_LocationChanged(object sender, EventArgs e)
        {
          //  this.Location = proj.vnnnet[proj.selNet].pos;
        }
        //*********************************************************
        private void label1_Click(object sender, EventArgs e)
        {
            lblConMx.Text = proj.vnnnet[thisNet].maxConnections.ToString();
        }
        //*********************************************************
        private void label16_Click(object sender, EventArgs e)
        {
            lblNuMx.Text = proj.vnnnet[thisNet].maxNeurons.ToString();
        }
        //**********************************************************
        private void DrawGrid(PictureBox pbox, int nx, int ny, int gx, int gy)
        {
            Pen pn = new Pen(Color.FromArgb(255, 200, 200), 1);
            Bitmap b = new Bitmap(gx * nx, gy * ny);
            Graphics g = Graphics.FromImage(b);
            g.FillRectangle(Brushes.LemonChiffon, new Rectangle(0, 0, b.Width, b.Height));
            for (int x = 0; x < b.Width; x += gx)
            {
                g.DrawLine(pn, new Point(x, 0), new Point(x, b.Height - 1));
            }
            for (int y = 0; y < b.Height; y += gy)
            {
                g.DrawLine(pn, new Point(0, y), new Point(b.Width - 1, y));
            }
            g.Dispose();
            pbox.Size = b.Size;
            pbox.Image = b;
        }
        //**********************************************************
        public struct GridMap
        {
            public short pos;
            public short netno;
        };
        int gx = 16;//grid width in pixels 
        int gy = 16;//grid height in pixels 
        int gnx = 130;//max horizental grid cells
        int gny = 120;//max vertical grid cells
        int magx = 4;//Grid cells per Net Column wirth
        int magy = 1;//Grid cells per Net Column height
        private VnnBpLib.VnnBpProj vnnproj;
        GridMap[,] grdMap;
        Point mouseDn;
        int nuNum;
        //**********************************************************
        public void PlotNetAll()
        {
            DrawGrid(pictureBox2, gnx, gny, gx, gy);
//            grdMap = new GridMap[gnx, gny];
            vnnproj = proj;
            if (vnnproj == null)
                return;
            if (vnnproj.vnnnet == null)
                return;
            if (vnnproj.vnnnet.Length == 0)
                return;
            for (int netNo = 0; netNo < vnnproj.vnnnet.Length; netNo++)
            {
                Pen pen = Pens.Blue;
                int ins = vnnproj.vnnnet[netNo].maxInputs;
                int outs = vnnproj.vnnnet[netNo].maxOutputs;
                int nus = vnnproj.vnnnet[netNo].maxNeurons;
                int cons = vnnproj.vnnnet[netNo].maxConnections;
                int[] lyrs = vnnproj.vnnnet[netNo].nuLayers;

                for (int n = 0; n < vnnproj.vnnnet[netNo].maxConnections; n++) //for (int n = 0; n < vnnproj.vnnnet[netNo].conn.Length; n++)
                {
                    int sn = vnnproj.vnnnet[netNo].conn[n].srcNuNo;
                    int dn = vnnproj.vnnnet[netNo].conn[n].dstNuNo;
                    int x1 = vnnproj.vnnnet[netNo].neuron[sn].gridPos.X;
                    int y1 = vnnproj.vnnnet[netNo].neuron[sn].gridPos.Y;
                    int x2 = vnnproj.vnnnet[netNo].neuron[dn].gridPos.X;
                    int y2 = vnnproj.vnnnet[netNo].neuron[dn].gridPos.Y;
                    DrawConnection(x1, y1, x2, y2, Pens.Gray);
                }

                for (int k = 0; k < vnnproj.vnnnet[netNo].neuron.Length; k++)
                {
                    int x0 = vnnproj.vnnnet[netNo].neuron[k].gridPos.X;
                    int y0 = vnnproj.vnnnet[netNo].neuron[k].gridPos.Y;
                    if ((x0 >= 0) & (y0 >= 0))
                    {
                        grdMap[x0, y0].pos = (short)(k + 1);//none number 
                        grdMap[x0, y0].netno = (short)(netNo + 1);
                    }
                    switch (vnnproj.vnnnet[netNo].neuron[k].ihono)
                    {
                        case VnnBp.VnnBpLib.NuType.None://none
                            break;
                        case VnnBp.VnnBpLib.NuType.In://input nuron
                            DrawInputNeuron(x0, y0, Pens.Blue);
                            break;
                        case VnnBp.VnnBpLib.NuType.Hdn://hidden nuron
                            DrawHiddenNeuron(x0, y0, Pens.Black);
                            break;
                        case VnnBp.VnnBpLib.NuType.Out://output nuron
                            DrawOutputNeuron(x0, y0, Pens.Red);
                            break;
                    };
                }
            }
            if (vnnproj.connP != null)
            {
                for (int i = 0; i < vnnproj.connP.Length; i++)
                {
                    int snet = vnnproj.connP[i].srcNetNo;
                    int dnet = vnnproj.connP[i].dstNetNo;
                    int snu = vnnproj.connP[i].srcNuNo;
                    int dnu = vnnproj.connP[i].dstNuNo;
                    int x1 = vnnproj.vnnnet[snet].neuron[snu].gridPos.X;
                    int y1 = vnnproj.vnnnet[snet].neuron[snu].gridPos.Y;
                    int x2 = vnnproj.vnnnet[dnet].neuron[dnu].gridPos.X;
                    int y2 = vnnproj.vnnnet[dnet].neuron[dnu].gridPos.Y;
                    DrawConnection(x1, y1, x2, y2, Pens.CadetBlue);
                }
            }
        }
        //**********************************************************        
        private void DrawConnection(int nx1, int ny1, int nx2, int ny2, Pen pen)
        {
            Bitmap b = (Bitmap)pictureBox2.Image;
            Graphics g = Graphics.FromImage(b);
            g.DrawLine(pen, nx1 * gx + gx / 2, ny1 * gy + gy / 2, nx2 * gx + gx / 2, ny2 * gy + gy / 2);
            g.Dispose();
            pictureBox2.Image = b;
        }
        //**********************************************************        
        private void DrawInputNeuron(int nx, int ny, Pen pen)
        {
            Bitmap b = (Bitmap)pictureBox2.Image;
            Graphics g = Graphics.FromImage(b);
            g.DrawEllipse(pen, new Rectangle(nx * gx + gx / 4, ny * gy + gy / 4, gx / 2, gy / 2));
            g.DrawLine(pen, nx * gx + gx / 2, ny * gy + gy / 2, nx * gx + gx / 5, ny * gy + gy / 5);
            g.DrawLine(pen, nx * gx + gx / 2, ny * gy + gy / 2, nx * gx + gx / 5, ny * gy + gy * 4 / 5);
            g.DrawLine(pen, nx * gx + gx / 5, ny * gy + gy / 5, nx * gx + gx / 5, ny * gy + gy * 4 / 5);
            g.Dispose();
            pictureBox2.Image = b;
        }
        //**********************************************************        
        private void DrawHiddenNeuron(int nx, int ny, Pen pen)
        {
            Bitmap b = (Bitmap)pictureBox2.Image;
            Graphics g = Graphics.FromImage(b);
            g.DrawEllipse(pen, new Rectangle(nx * gx + gx / 4, ny * gy + gy / 4, gx / 2, gy / 2));
            g.Dispose();
            pictureBox2.Image = b;
        }
        //**********************************************************        
        private void DrawOutputNeuron(int nx, int ny, Pen pen)
        {
            Bitmap b = (Bitmap)pictureBox2.Image;
            Graphics g = Graphics.FromImage(b);
            g.DrawEllipse(pen, new Rectangle(nx * gx + gx / 4, ny * gy + gy / 4, gx / 2, gy / 2));
            g.DrawLine(pen, nx * gx + gx * 7 / 8, ny * gy + gy / 2, nx * gx + gx / 2, ny * gy + gy / 5);
            g.DrawLine(pen, nx * gx + gx * 7 / 8, ny * gy + gy / 2, nx * gx + gx / 2, ny * gy + gy * 4 / 5);
            g.DrawLine(pen, nx * gx + gx / 2, ny * gy + gy / 5, nx * gx + gx / 2, ny * gy + gy * 4 / 5);
            g.Dispose();
            pictureBox2.Image = b;
        }
        //**********************************************************
        public void InitializeNeuronsPosition2()
        {
            // grdMap = new GridMap[gnx, gny];
            if (proj == null)
                return;
            if (proj.vnnnet == null)
                return;
            grdMap = new GridMap[gnx, gny];
            int[] lyrs = proj.vnnnet[proj.selNet].nuLayers;
            int mx = lyrs.Length;
            int my = 0;
            for (int i = 0; i < lyrs.Length; i++)
            {
                if (my < lyrs[i])
                    my = lyrs[i];
            }
            short k = 0;
            for (int x = 0; x < lyrs.Length; x++)
            {
                int w = (my - lyrs[x]) / 2;
                for (int y = 0; y < lyrs[x]; y++)
                {
                    short x0 = (short)(magx + x * magx);
                    short y0 = (short)(magy + (y + w) * magy);
                    proj.vnnnet[proj.selNet].neuron[k].gridPos.X = x0;
                    proj.vnnnet[proj.selNet].neuron[k].gridPos.Y = y0;
                    grdMap[x0, y0].pos = (short)(k + 1);//none number 
                    grdMap[x0, y0].netno = (short)(proj.selNet + 1);
                    k++;
                }
            }
        }
        //*********************************************************
        private void pictureBox2_MouseDown(object sender, MouseEventArgs e)
        {
            mouseDn = new Point(e.X, e.Y);
            nuNum = ShowNeuronProperty(e);
            PlotNetAll();
            tstxbxNuTyp.Text = nuNum.ToString();
            if (tsComboNu.SelectedIndex == (int)EditType.VIEW)
            {
                tstxbxNuTyp.Text = nuNum.ToString();
                int fno = (int)proj.vnnnet[0].neuron[nuNum - 1].funno;
                tstxbxNuTyp.Text = nuNum.ToString() + ": " + VnnBp.VnnBpLib.VnnBpNet.funName[fno];
            }
            if (tsComboNu.SelectedIndex == (int)EditType.FUN)
            {
                tstxbxNuTyp.Text = nuNum.ToString();
                if (nuNum > 0)
                {
                    int fno = (int)proj.vnnnet[0].neuron[nuNum - 1].funno;
                    tstxbxNuTyp.Text = nuNum.ToString() + ": " + VnnBp.VnnBpLib.VnnBpNet.funName[fno];
                }
            }
            if (tsComboNu.SelectedIndex == (int)EditType.DRAG)
            {
                nuNum--;
                DrawInputNeuron(e, Pens.LemonChiffon);
                DrawOutputNeuron(e, Pens.LemonChiffon);
            }
            this.Cursor = Cursors.Hand;

        }
        //*********************************************************
        private void pictureBox2_MouseMove(object sender, MouseEventArgs e)
        {

        }
        //*********************************************************
        private void pictureBox2_MouseUp(object sender, MouseEventArgs e)
        {
            if (tsComboNu.SelectedIndex == (int)EditType.DRAG)
            {
                if (nuNum >= 0)
                {
                    if (e.Button == MouseButtons.Left)
                    {
                        vnnproj.vnnnet[vnnproj.selNet].neuron[nuNum].gridPos.X = (short)(((e.X / gx) / magx) * magx);
                        vnnproj.vnnnet[vnnproj.selNet].neuron[nuNum].gridPos.Y = (short)(((e.Y / gy) / magy) * magy);
                        //InitializeNeuronsPosition2();
                    }
                    if (e.Button == MouseButtons.Right)
                    {
                        int dx = e.X - mouseDn.X;
                        int dy = e.Y - mouseDn.Y;
                        for (int i = 0; i < vnnproj.vnnnet[vnnproj.selNet].neuron.Length; i++)
                        {
                            vnnproj.vnnnet[vnnproj.selNet].neuron[i].gridPos.X += (short)(((dx / gx) / magx) * magx);
                            vnnproj.vnnnet[vnnproj.selNet].neuron[i].gridPos.Y += (short)(((dy / gy) / magy) * magy);
                            // InitializeNeuronsPosition2();
                        }
                    }
                    //editType = EditType.NetUpdate;
                    grdMap = new GridMap[gnx, gny];
                    PlotNetAll();
                    proj.vnnnet[thisNet].UpdateNet();
                }
            }
            if (tsComboNu.SelectedIndex == (int)EditType.FUN)
            {
                tstxbxNuTyp.Text = nuNum.ToString();
                if (nuNum > 0)
                {
                    proj.vnnnet[0].neuron[nuNum - 1].funno = (short)tsComboNuFun.SelectedIndex;
                    tstxbxNuTyp.Text = nuNum.ToString() + ": " + VnnBp.VnnBpLib.VnnBpNet.funName[proj.vnnnet[0].neuron[nuNum - 1].funno];
                }
            }
            this.Cursor = Cursors.Arrow;
        }
        //**********************************************************        
        private short ShowNeuronProperty(MouseEventArgs e)
        {
            string[] nuTypNm = new string[] { "none", "in", "out", "hdn" };
            int nx = (e.X / gx);// / magx;
            int ny = (e.Y / gy);// / magy;
            short nuno = grdMap[nx, ny].pos;
            vnnproj.selNet = 0;
            short netno = (short)(vnnproj.selNet + 1);
            string st1 = "(" + nx.ToString() + "," + ny.ToString() + ") " + nuno.ToString() + " NetNo:" + netno.ToString();
            //toolStatusInfo.Text = st1;
            return nuno;
        }
        //**********************************************************        
        private void DrawInputNeuron(MouseEventArgs e, Pen pen)
        {
            int nx = (e.X / gx) / magx * magx;
            int ny = (e.Y / gy) / magy * magy;
            //if (pos[nx, ny] != 0)
            if (grdMap[nx, ny].pos != 0)
            {
                // SystemSounds.Asterisk.Play();
                return;
            }
            grdMap[nx, ny].pos = -(short)VnnBp.VnnBpLib.NuType.In;
            grdMap[nx, ny].netno = (short)(vnnproj.selNet + 1);//??
            Bitmap b = (Bitmap)pictureBox1.Image;
            Graphics g = Graphics.FromImage(b);
            g.DrawEllipse(pen, new Rectangle(nx * gx + gx / 4, ny * gy + gy / 4, gx / 2, gy / 2));
            g.DrawLine(pen, nx * gx + gx / 2, ny * gy + gy / 2, nx * gx + gx / 5, ny * gy + gy / 5);
            g.DrawLine(pen, nx * gx + gx / 2, ny * gy + gy / 2, nx * gx + gx / 5, ny * gy + gy * 4 / 5);
            g.DrawLine(pen, nx * gx + gx / 5, ny * gy + gy / 5, nx * gx + gx / 5, ny * gy + gy * 4 / 5);
            g.Dispose();
            pictureBox1.Image = b;
        }
        //**********************************************************        
        private void DrawOutputNeuron(MouseEventArgs e, Pen pen)
        {
            //int nx = e.X / gx;
            //int ny = e.Y / gy;
            int nx = (e.X / gx) / magx * magx;
            int ny = (e.Y / gy) / magy * magy;
            if (grdMap[nx, ny].pos != 0)
            {
                //SystemSounds.Asterisk.Play();
                return;
            }
            grdMap[nx, ny].pos = -(short)VnnBp.VnnBpLib.NuType.Out;
            grdMap[nx, ny].netno = (short)(vnnproj.selNet + 1);//??
            Bitmap b = (Bitmap)pictureBox1.Image;
            Graphics g = Graphics.FromImage(b);
            g.DrawEllipse(pen, new Rectangle(nx * gx + gx / 4, ny * gy + gy / 4, gx / 2, gy / 2));
            g.DrawLine(pen, nx * gx + gx * 7 / 8, ny * gy + gy / 2, nx * gx + gx / 2, ny * gy + gy / 5);
            g.DrawLine(pen, nx * gx + gx * 7 / 8, ny * gy + gy / 2, nx * gx + gx / 2, ny * gy + gy * 4 / 5);
            g.DrawLine(pen, nx * gx + gx / 2, ny * gy + gy / 5, nx * gx + gx / 2, ny * gy + gy * 4 / 5);
            g.Dispose();
            pictureBox1.Image = b;
        }
        //**********************************************************
        private void tsComboNu_Click(object sender, EventArgs e)
        {
            if (tsComboNu.SelectedIndex == 2)//Fun
            {
                tsComboNuFun.Visible = true;
            }
            else
            {
                tsComboNuFun.Visible = false;
            }
        }
        //**********************************************************
        private void btnOptimizeNeuronPosition_Click(object sender, EventArgs e)
        {
            InitializeNeuronsPosition2();
            PlotNetAll();
            int netNo = 0;
            int[] lyrs = vnnproj.vnnnet[netNo].nuLayers;
            int[][] tbl = new int[0][];
            for (int n = 0; n < vnnproj.vnnnet[netNo].maxNeurons; n++)
            {
                int lno = vnnproj.vnnnet[netNo].neuron[n].netpos.lyrno;
                int rno = vnnproj.vnnnet[netNo].neuron[n].netpos.rowno;
            }
            float conLen = GetConnectionLength();
            tstxbxNuTyp.Text = ((int)conLen).ToString();
        }
        //**********************************************************
        private float GetConnectionLength()
        {
            int netNo = 0;
            float sum = 0;
            for (int n = 0; n < vnnproj.vnnnet[netNo].maxConnections; n++) //for (int n = 0; n < vnnproj.vnnnet[netNo].conn.Length; n++)
            {
                int sn = vnnproj.vnnnet[netNo].conn[n].srcNuNo;
                int dn = vnnproj.vnnnet[netNo].conn[n].dstNuNo;
                int x1 = vnnproj.vnnnet[netNo].neuron[sn].gridPos.X;
                int y1 = vnnproj.vnnnet[netNo].neuron[sn].gridPos.Y;
                int x2 = vnnproj.vnnnet[netNo].neuron[dn].gridPos.X;
                int y2 = vnnproj.vnnnet[netNo].neuron[dn].gridPos.Y;
                float dist = DistanceP1P2(x1, y1, x2, y2);
                sum += dist;
            }

            return sum;
        }
        //*********************************************************
        private float DistanceP1P2(float x1, float y1, float x2, float y2)
        {
            float dist = (float)Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2));
            return dist;
        }
        //*********************************************************
    }
}