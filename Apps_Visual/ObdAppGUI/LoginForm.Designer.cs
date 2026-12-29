namespace Apps_Visual.ObdAppGUI {
    partial class frmBASE {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing) {
            if (disposing && (components != null)) {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent() {
            System.ComponentModel.ComponentResourceManager resources = new System.ComponentModel.ComponentResourceManager(typeof(frmBASE));
            pnlPrincipal = new Panel();
            splitPrincipal = new SplitContainer();
            pnlInfo = new Panel();
            flpVistasAbiertas = new FlowLayoutPanel();
            msMenu = new MenuStrip();
            msVisual = new ToolStripMenuItem();
            msApagar = new ToolStripMenuItem();
            pnlPrincipal.SuspendLayout();
            ((System.ComponentModel.ISupportInitialize)splitPrincipal).BeginInit();
            splitPrincipal.Panel1.SuspendLayout();
            splitPrincipal.SuspendLayout();
            pnlInfo.SuspendLayout();
            msMenu.SuspendLayout();
            SuspendLayout();
            // 
            // pnlPrincipal
            // 
            pnlPrincipal.BackColor = Color.White;
            pnlPrincipal.Controls.Add(splitPrincipal);
            pnlPrincipal.Controls.Add(msMenu);
            pnlPrincipal.Dock = DockStyle.Fill;
            pnlPrincipal.Location = new Point(0, 0);
            pnlPrincipal.Name = "pnlPrincipal";
            pnlPrincipal.Size = new Size(791, 406);
            pnlPrincipal.TabIndex = 0;
            // 
            // splitPrincipal
            // 
            splitPrincipal.Dock = DockStyle.Fill;
            splitPrincipal.IsSplitterFixed = true;
            splitPrincipal.Location = new Point(0, 33);
            splitPrincipal.Name = "splitPrincipal";
            // 
            // splitPrincipal.Panel1
            // 
            splitPrincipal.Panel1.Controls.Add(pnlInfo);
            splitPrincipal.Size = new Size(791, 373);
            splitPrincipal.SplitterDistance = 105;
            splitPrincipal.SplitterWidth = 1;
            splitPrincipal.TabIndex = 0;
            splitPrincipal.TabStop = false;
            // 
            // pnlInfo
            // 
            pnlInfo.BackColor = Color.Crimson;
            pnlInfo.Controls.Add(flpVistasAbiertas);
            pnlInfo.Dock = DockStyle.Fill;
            pnlInfo.Location = new Point(0, 0);
            pnlInfo.Name = "pnlInfo";
            pnlInfo.Size = new Size(105, 373);
            pnlInfo.TabIndex = 0;
            // 
            // flpVistasAbiertas
            // 
            flpVistasAbiertas.AutoScroll = true;
            flpVistasAbiertas.BackColor = Color.Crimson;
            flpVistasAbiertas.Dock = DockStyle.Fill;
            flpVistasAbiertas.FlowDirection = FlowDirection.TopDown;
            flpVistasAbiertas.Location = new Point(0, 0);
            flpVistasAbiertas.Name = "flpVistasAbiertas";
            flpVistasAbiertas.Size = new Size(105, 373);
            flpVistasAbiertas.TabIndex = 1;
            // 
            // msMenu
            // 
            msMenu.Font = new Font("Segoe UI", 14.25F);
            msMenu.Items.AddRange(new ToolStripItem[] { msVisual, msApagar });
            msMenu.Location = new Point(0, 0);
            msMenu.Name = "msMenu";
            msMenu.Size = new Size(791, 33);
            msMenu.TabIndex = 1;
            msMenu.Text = "menuStrip1";
            // 
            // msVisual
            // 
            msVisual.Name = "msVisual";
            msVisual.Size = new Size(170, 29);
            msVisual.Text = "Inspección Visual";
            msVisual.Click += msVisual_Click;
            // 
            // msApagar
            // 
            msApagar.Name = "msApagar";
            msApagar.Size = new Size(85, 29);
            msApagar.Text = "Apagar";
            msApagar.Click += msApagar_Click;
            // 
            // frmBASE
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            AutoSize = true;
            ClientSize = new Size(791, 406);
            ControlBox = false;
            Controls.Add(pnlPrincipal);
            Icon = (Icon)resources.GetObject("$this.Icon");
            MdiChildrenMinimizedAnchorBottom = false;
            MinimizeBox = false;
            Name = "frmBASE";
            StartPosition = FormStartPosition.CenterScreen;
            WindowState = FormWindowState.Maximized;
            FormClosing += frmBASE_FormClosing;
            Load += LoginForm_Load;
            pnlPrincipal.ResumeLayout(false);
            pnlPrincipal.PerformLayout();
            splitPrincipal.Panel1.ResumeLayout(false);
            ((System.ComponentModel.ISupportInitialize)splitPrincipal).EndInit();
            splitPrincipal.ResumeLayout(false);
            pnlInfo.ResumeLayout(false);
            msMenu.ResumeLayout(false);
            msMenu.PerformLayout();
            ResumeLayout(false);
        }

        #endregion

        private Panel pnlPrincipal;
        private MenuStrip msMenu;
        private ToolStripMenuItem msVisual;
        private ToolStripMenuItem msApagar;
        private SplitContainer splitPrincipal;
        private Panel pnlInfo;
        private FlowLayoutPanel flpVistasAbiertas;
    }
}