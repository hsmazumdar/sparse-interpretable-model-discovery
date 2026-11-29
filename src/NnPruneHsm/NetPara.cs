using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Text;
using System.Windows.Forms;
using System.IO;
using System.Globalization;

namespace VnnBp
{
    public partial class NetPara : Form
    {
        //*****************************************************
        public VnnBpLib.VnnBpProj proj;
        public VnnBpDemo demo;
        public string netConfigStr = "";
        public string netDetail = "";
        public int netNo = -1;
        //*****************************************************
        public NetPara()
        {
            InitializeComponent();
            connTypeCoboBx.SelectedIndex = 1;
        }
        //*****************************************************
        private void btnExit_Click(object sender, EventArgs e)
        {

            netConfigStr = "";
            this.Close();
        }
        //*****************************************************
        private void btnConfirm_Click(object sender, EventArgs e)
        {
            string name = netNameTxBx.Text;
            string conTyp = connTypeCoboBx.SelectedItem.ToString();
            if (conTyp == "Partly Conn" && !AskPartialPercent()) //Hsm 23112026
                return;                                          // cancelled: stay in this dialog
            if (conTyp == "Partly Conn" && !AskMixedTypes())     //Hsm 29112026 Step 4
                return;
            netConfigStr = name + "," + txBxInNu.Text + ',' + txBxOutNu.Text + ',' + conTyp + ',' + txBxHdnNu.Text;
            string[] lns = new string[9];
            lns[0] = netNameTxBx.Text;
            lns[1] = txBxInNu.Text;
            lns[2] = txBxHdnNu.Text;
            lns[3] = txBxOutNu.Text;
            lns[4] = connTypeCoboBx.SelectedIndex.ToString();
            lns[5] = rtbxDetails.Text;
            lns[6] = VnnBpLib.VnnBpNet.PartialPercent.ToString(CultureInfo.InvariantCulture);
            lns[7] = VnnBpLib.VnnBpNet.MixedTypes ? "1" : "0";        //Hsm 29112026 Step 4
            lns[8] = VnnBpLib.VnnBpNet.MixedTypePool;
            netDetail = rtbxDetails.Text; 
            File.WriteAllLines("NetPara.txt", lns);
            this.Close();
        }
        //*****************************************************
        // Partly Conn: show the fully connected count (no within-layer connections) and ask what percentage to keep.
        private bool AskPartialPercent()
        {
            int[] lyr;
            try
            {
                lyr = ParseLayers();
            }
            catch
            {
                MessageBox.Show("Please check the neuron numbers (hidden layers e.g. 10,10,10).", "Partly Conn");
                return false;
            }
            int full = VnnBpLib.VnnBpNet.CrossLayerCount(lyr);
            for (; ; )
            {
                string ans = PromptText("Partly Conn",
                    "Fully connected net (no connections within a layer): " + full + " connections.\r\n\r\n" +
                    "Percentage of these to connect at random (1-100):",
                    VnnBpLib.VnnBpNet.PartialPercent.ToString(CultureInfo.InvariantCulture));
                if (ans == null)
                    return false;
                double pct;
                if (double.TryParse(ans.Trim().TrimEnd('%').Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out pct) && pct > 0 && pct <= 100)
                {
                    VnnBpLib.VnnBpNet.PartialPercent = pct;
                    return true;
                }
                MessageBox.Show("Please enter a number between 1 and 100.", "Partly Conn");
            }
        }
        //*****************************************************
        // Step 4 (Hsm 29112026): random mixed neuron types for the hidden neurons of a new Partly Conn net.
        // Answer "no" (or 0 / off) for all hidden neurons exp+ as before; otherwise a list such as
        // "y=x:20,exp+:20,exp+-:20,sqrt:20,sq:20" (type:share; sqrt = quadratic-sigmoid, sq = quadratic-linear).
        private bool AskMixedTypes()
        {
            string cur = VnnBpLib.VnnBpNet.MixedTypes ? VnnBpLib.VnnBpNet.MixedTypePool : "no";
            for (; ; )
            {
                string ans = PromptText("Mixed neuron types",
                    "Hidden neuron types, as type:share (y=x, exp+, exp+-, sqrt, sq),\r\n" +
                    "e.g. y=x:20,exp+:20,exp+-:20,sqrt:20,sq:20   -  or  no  = all exp+ as before:",
                    cur);
                if (ans == null)
                    return false;
                string a = ans.Trim();
                string al = a.ToLowerInvariant();
                if (al == "" || al == "no" || al == "0" || al == "off" || al == "none")
                {
                    VnnBpLib.VnnBpNet.MixedTypes = false;
                    return true;
                }
                short[] fun;
                double[] share;
                string err;
                if (VnnBpLib.VnnBpNet.ParseTypePool(a, out fun, out share, out err))
                {
                    VnnBpLib.VnnBpNet.MixedTypes = true;
                    VnnBpLib.VnnBpNet.MixedTypePool = a;
                    return true;
                }
                MessageBox.Show("Type list not valid: " + err, "Mixed neuron types");
                cur = a;
            }
        }
        //*****************************************************
        private int[] ParseLayers()
        {
            List<int> l = new List<int>();
            l.Add(int.Parse(txBxInNu.Text.Trim()));
            foreach (string w in txBxHdnNu.Text.Split(','))
            {
                string t = w.Trim();
                if (t == "" || t == "0")
                    continue;
                l.Add(int.Parse(t));
            }
            l.Add(int.Parse(txBxOutNu.Text.Trim()));
            return l.ToArray();
        }
        //*****************************************************
        // Small input box (returns null on Cancel).
        private static string PromptText(string title, string message, string value)
        {
            using (Form f = new Form())
            {
                f.Text = title;
                f.FormBorderStyle = FormBorderStyle.FixedDialog;
                f.StartPosition = FormStartPosition.CenterParent;
                f.MinimizeBox = false;
                f.MaximizeBox = false;
                f.ClientSize = new Size(380, 140);
                Label lb = new Label();
                lb.Text = message;
                lb.SetBounds(12, 10, 356, 60);
                TextBox tb = new TextBox();
                tb.Text = value;
                tb.SetBounds(12, 74, 356, 22);   //Hsm 29112026: wide enough for the type list
                Button ok = new Button();
                ok.Text = "OK";
                ok.DialogResult = DialogResult.OK;
                ok.SetBounds(212, 104, 75, 25);
                Button cancel = new Button();
                cancel.Text = "Cancel";
                cancel.DialogResult = DialogResult.Cancel;
                cancel.SetBounds(293, 104, 75, 25);
                f.Controls.AddRange(new Control[] { lb, tb, ok, cancel });
                f.AcceptButton = ok;
                f.CancelButton = cancel;
                return f.ShowDialog() == DialogResult.OK ? tb.Text : null;
            }
        }
        //*****************************************************
        private void NetPara_Shown(object sender, EventArgs e)
        {
            if (File.Exists("NetPara.txt"))
            {
                string[] lns = File.ReadAllLines("NetPara.txt");
                netNameTxBx.Text = lns[0];
                txBxInNu.Text = lns[1];
                txBxHdnNu.Text = lns[2];
                txBxOutNu.Text = lns[3];
                int no = int.Parse(lns[4]);
                connTypeCoboBx.SelectedIndex = no;
                double pct;
                if (lns.Length > 6 && double.TryParse(lns[6], NumberStyles.Float, CultureInfo.InvariantCulture, out pct) && pct > 0 && pct <= 100)
                    VnnBpLib.VnnBpNet.PartialPercent = pct;            // last percentage used
                if (lns.Length > 8)                                    // Step 4: last type mix used
                {
                    VnnBpLib.VnnBpNet.MixedTypes = lns[7].Trim() == "1";
                    if (lns[8].Trim() != "")
                        VnnBpLib.VnnBpNet.MixedTypePool = lns[8].Trim();
                }
            }
            netNo = 0;
            return;
            //if (proj.vnnnet == null)
            //{
            //    netNo = 1;
            //    txBxInNu.Text = "4";
            //    txBxOutNu.Text = "2";
            //    txBxHdnNu.Text = "5,4"; ;
            //    return;
            //}
            //else
            //{
            //    netNo = proj.vnnnet.Length + 1;
            //}
        }
        //*****************************************************
        private void btnLoadNet_Click(object sender, EventArgs e)
        {
            string netFlnm = "";
            if (File.Exists(@"netPath.txt"))
            {
                netFlnm = File.ReadAllText(@"netPath.txt");
            }
            openFileDialog1.InitialDirectory = netFlnm;
            openFileDialog1.FileName = netFlnm;
            openFileDialog1.Title = "Select Net Files(*.net)";
            openFileDialog1.Filter = "Data (*.net)|*.net|" + "All files (*.*)|*.*";
            if (openFileDialog1.ShowDialog() == DialogResult.Cancel)
            {
                return;
            }
            netFlnm = openFileDialog1.FileName;
            File.WriteAllText(@"netPath.txt", netFlnm);
            VnnBpLib.VnnBpLodSav ldsv = new VnnBp.VnnBpLib.VnnBpLodSav();
            ldsv.LoadProjData(netFlnm);
            proj = (VnnBpLib.VnnBpProj)ldsv.proj;
            demo.train = new TrainThisNet();
            demo.train.proj = proj;
            demo.train.demo = demo;
            int[] lyr = proj.vnnnet[0].nuLayers;
            string lyrstr = "";
            for (int i = 1; i < lyr.Length-1; i++)
            {
                lyrstr += lyr[i].ToString() + ",";    
            }
            lyrstr = lyrstr.TrimEnd(',');
            netNameTxBx.Text = proj.vnnnet[0].netName;
            txBxInNu.Text = proj.vnnnet[0].maxInputs.ToString();
            txBxHdnNu.Text = lyrstr;
            txBxOutNu.Text = proj.vnnnet[0].maxOutputs.ToString();
            connTypeCoboBx.SelectedIndex = proj.vnnnet[0].connTypeNo;
            rtbxDetails.Text = proj.vnnnet[0].netDetail;
            demo.train.InitializeNeuronsPosition2();
            demo.train.PlotNetAll();
            demo.pbxNetVw.Image = demo.train.pictureBox2.Image;
        }
        //*****************************************************
        private void btnSaveNet_Click(object sender, EventArgs e)
        {
            if (proj.vnnnet == null)
            {
                string name = netNameTxBx.Text;
                string conTyp = connTypeCoboBx.SelectedItem.ToString();
                netConfigStr = name + "," + txBxInNu.Text + ',' + txBxOutNu.Text + ',' + conTyp + ',' + txBxHdnNu.Text;
                netDetail = rtbxDetails.Text;
                bool r1 = proj.AddNet(netConfigStr, netDetail);
                if (r1 == false)
                {
                    MessageBox.Show(proj.errMsg);
                    return;
                }
            }
            string dataFlnm = "";
            if (File.Exists(@"netPath.txt"))
            {
                dataFlnm = File.ReadAllText(@"netPath.txt");
            }
            saveFileDialog1.Title = "Enter Save Net File Name(*.net)";
            saveFileDialog1.InitialDirectory = dataFlnm;
            saveFileDialog1.FileName = dataFlnm;
            saveFileDialog1.Filter = "Data (*.net)|*.net|" + "All files (*.*)|*.*";
            DialogResult r = saveFileDialog1.ShowDialog();
            if (r == System.Windows.Forms.DialogResult.Cancel)
                return;
            demo.netFlnm = saveFileDialog1.FileName;
            File.WriteAllText(@"netPath.txt", demo.netFlnm);

            VnnBpLib.VnnBpLodSav ldsv = new VnnBp.VnnBpLib.VnnBpLodSav(proj);
            ldsv.proj=proj;
            ldsv.SaveProjFile(demo.netFlnm);
            string buf = File.ReadAllText(demo.netFlnm);//test only
        }
        //*****************************************************
    }
}