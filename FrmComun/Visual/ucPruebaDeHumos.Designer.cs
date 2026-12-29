namespace FrmComun.Visual {
    partial class ucPruebaDeHumos {
        /// <summary> 
        /// Variable del diseñador necesaria.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary> 
        /// Limpiar los recursos que se estén usando.
        /// </summary>
        /// <param name="disposing">true si los recursos administrados se deben desechar; false en caso contrario.</param>
        protected override void Dispose(bool disposing) {
            if (disposing && (components != null)) {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Código generado por el Diseñador de componentes

        /// <summary> 
        /// Método necesario para admitir el Diseñador. No se puede modificar
        /// el contenido de este método con el editor de código.
        /// </summary>
        private void InitializeComponent() {
            pnlPrincipal = new Panel();
            pnlTrabajo = new Panel();
            pnlFooter = new Panel();
            flpFooter = new FlowLayoutPanel();
            btnComenzar = new Button();
            pnlHeader = new Panel();
            lblTitulo = new Label();
            pnlPrincipal.SuspendLayout();
            pnlFooter.SuspendLayout();
            flpFooter.SuspendLayout();
            pnlHeader.SuspendLayout();
            SuspendLayout();
            // 
            // pnlPrincipal
            // 
            pnlPrincipal.BackColor = Color.White;
            pnlPrincipal.Controls.Add(pnlTrabajo);
            pnlPrincipal.Controls.Add(pnlFooter);
            pnlPrincipal.Controls.Add(pnlHeader);
            pnlPrincipal.Dock = DockStyle.Fill;
            pnlPrincipal.Location = new Point(0, 0);
            pnlPrincipal.Name = "pnlPrincipal";
            pnlPrincipal.Size = new Size(946, 515);
            pnlPrincipal.TabIndex = 0;
            // 
            // pnlTrabajo
            // 
            pnlTrabajo.Dock = DockStyle.Fill;
            pnlTrabajo.Location = new Point(0, 60);
            pnlTrabajo.Name = "pnlTrabajo";
            pnlTrabajo.Size = new Size(946, 370);
            pnlTrabajo.TabIndex = 2;
            // 
            // pnlFooter
            // 
            pnlFooter.Controls.Add(flpFooter);
            pnlFooter.Dock = DockStyle.Bottom;
            pnlFooter.Location = new Point(0, 430);
            pnlFooter.Name = "pnlFooter";
            pnlFooter.Size = new Size(946, 85);
            pnlFooter.TabIndex = 1;
            // 
            // flpFooter
            // 
            flpFooter.AutoScroll = true;
            flpFooter.Controls.Add(btnComenzar);
            flpFooter.Dock = DockStyle.Fill;
            flpFooter.FlowDirection = FlowDirection.RightToLeft;
            flpFooter.Location = new Point(0, 0);
            flpFooter.Name = "flpFooter";
            flpFooter.Size = new Size(946, 85);
            flpFooter.TabIndex = 0;
            flpFooter.WrapContents = false;
            // 
            // btnComenzar
            // 
            btnComenzar.BackColor = Color.Crimson;
            btnComenzar.FlatAppearance.BorderSize = 0;
            btnComenzar.FlatStyle = FlatStyle.Flat;
            btnComenzar.Font = new Font("Segoe UI", 14F);
            btnComenzar.ForeColor = Color.White;
            btnComenzar.Location = new Point(781, 3);
            btnComenzar.Name = "btnComenzar";
            btnComenzar.Size = new Size(162, 55);
            btnComenzar.TabIndex = 1;
            btnComenzar.Text = "Comenzar";
            btnComenzar.UseVisualStyleBackColor = false;
            btnComenzar.Click += btnComenzar_Click;
            // 
            // pnlHeader
            // 
            pnlHeader.Controls.Add(lblTitulo);
            pnlHeader.Dock = DockStyle.Top;
            pnlHeader.Location = new Point(0, 0);
            pnlHeader.Name = "pnlHeader";
            pnlHeader.Size = new Size(946, 60);
            pnlHeader.TabIndex = 0;
            // 
            // lblTitulo
            // 
            lblTitulo.Dock = DockStyle.Fill;
            lblTitulo.Font = new Font("Segoe UI", 24F);
            lblTitulo.Location = new Point(0, 0);
            lblTitulo.Name = "lblTitulo";
            lblTitulo.Size = new Size(946, 60);
            lblTitulo.TabIndex = 0;
            lblTitulo.Text = "Prueba de Humos";
            lblTitulo.TextAlign = ContentAlignment.MiddleCenter;
            // 
            // ucPruebaDeHumos
            // 
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            Controls.Add(pnlPrincipal);
            Name = "ucPruebaDeHumos";
            Size = new Size(946, 515);
            pnlPrincipal.ResumeLayout(false);
            pnlFooter.ResumeLayout(false);
            flpFooter.ResumeLayout(false);
            pnlHeader.ResumeLayout(false);
            ResumeLayout(false);
        }

        #endregion

        private Panel pnlPrincipal;
        private Panel pnlFooter;
        private FlowLayoutPanel flpFooter;
        private Panel pnlHeader;
        private Label lblTitulo;
        private Panel pnlTrabajo;
        private Button btnComenzar;
    }
}
