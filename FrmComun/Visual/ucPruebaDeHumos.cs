using  FontAwesome.Sharp;
using SQLSIVEV.Infrastructure.Services;
using System.Drawing.Drawing2D;

namespace FrmComun.Visual {
    public partial class ucPruebaDeHumos : UserControl {
        public VisualRegistroWindows visual;
        private TaskCompletionSource<bool>? _tcsResultado;

        private IconPictureBox _presentacion;
        private Label _instrucciones;
        private int _paso = 0;
        private bool _presentacionTerminada;
        private readonly List<(IconChar Icono, string Mensaje)> _pasos = new();

        private readonly System.Windows.Forms.Timer _timerPresentacion = new() {
            Interval = 1500
        };
        // Presentación previa a la prueba. No mide el tiempo de la prueba real.
        private static readonly Color HumosAcento = Color.FromArgb(216, 15, 59);
        private static readonly Color HumosAcentoOscuro = Color.FromArgb(161, 21, 55);
        private static readonly Color HumosRosa = Color.FromArgb(253, 237, 241);
        private static readonly Color HumosFondo = Color.FromArgb(246, 247, 249);
        private static readonly Color HumosTexto = Color.FromArgb(36, 43, 53);
        private static readonly Color HumosSecundario = Color.FromArgb(90, 99, 113);

        private sealed record PasoPresentacionHumos(
            IconChar Icono,
            string Titulo,
            string Texto
        );

        private readonly System.Windows.Forms.Timer _timerPresentacionHumos =
            new() { Interval = 2500 };

        private List<PasoPresentacionHumos> _pasosPresentacionHumos = new();
        private int _indicePresentacionHumos;
        private bool _presentacionHumosActiva;
        private bool _presentacionHumosInicializada;
        private bool _presentacionHumosDispuesta;

        private IconPictureBox? _iconoPresentacionHumos;
        private Label? _contadorPresentacionHumos;
        private Label? _tituloPresentacionHumos;
        private Label? _textoPresentacionHumos;
        private FlowLayoutPanel? _indicadoresPresentacionHumos;


        public ucPruebaDeHumos() {
            InitializeComponent();
            Instrucciones();
        }

        private void Instrucciones() {
            _presentacion = new IconPictureBox {
                Dock = DockStyle.Fill,
                IconChar = IconChar.CarSide,
                IconColor = Color.FromArgb(37, 99, 235),
                SizeMode = PictureBoxSizeMode.Zoom
            };

            _instrucciones = new Label {
                Dock = DockStyle.Bottom,
                Height = 100,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", 14, FontStyle.Bold),
                ForeColor = Color.Black,
                AutoSize = false,
                Text = "Inspección visual de humos"
            };

            pnlTrabajo.Controls.Add(_presentacion);
            pnlTrabajo.Controls.Add(_instrucciones);

            _timerPresentacion.Tick += TimerPresentacion_Tick;

            Disposed += (_, _) => _timerPresentacion.Dispose();

            btnComenzar.Enabled = false;
        }
        // Llamar tras InitializeComponent(), en lugar de Instrucciones().
        private void InicializarPresentacionHumos() {
            if (_presentacionHumosInicializada)
                return;

            _presentacionHumosInicializada = true;

            pnlTrabajo.SuspendLayout();
            try {
                pnlTrabajo.BackColor = HumosFondo;

                var marco = new TableLayoutPanel {
                    Dock = DockStyle.Fill,
                    BackColor = HumosFondo,
                    ColumnCount = 3,
                    RowCount = 3,
                    Margin = Padding.Empty,
                    Padding = Padding.Empty
                };

                marco.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12F));
                marco.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 76F));
                marco.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 12F));
                marco.RowStyles.Add(new RowStyle(SizeType.Percent, 9F));
                marco.RowStyles.Add(new RowStyle(SizeType.Percent, 82F));
                marco.RowStyles.Add(new RowStyle(SizeType.Percent, 9F));

                var borde = new Panel {
                    Dock = DockStyle.Fill,
                    BackColor = Color.FromArgb(229, 231, 235),
                    Padding = new Padding(1),
                    Margin = Padding.Empty
                };

                var tarjeta = new TableLayoutPanel {
                    Dock = DockStyle.Fill,
                    BackColor = Color.White,
                    ColumnCount = 1,
                    RowCount = 5,
                    Padding = new Padding(24, 12, 24, 12),
                    Margin = Padding.Empty
                };
                tarjeta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
                tarjeta.RowStyles.Add(new RowStyle(SizeType.Percent, 12F));
                tarjeta.RowStyles.Add(new RowStyle(SizeType.Percent, 38F));
                tarjeta.RowStyles.Add(new RowStyle(SizeType.Percent, 15F));
                tarjeta.RowStyles.Add(new RowStyle(SizeType.Percent, 23F));
                tarjeta.RowStyles.Add(new RowStyle(SizeType.Percent, 12F));

                _contadorPresentacionHumos = CrearEtiquetaHumos(11, FontStyle.Bold, HumosAcentoOscuro);
                _tituloPresentacionHumos = CrearEtiquetaHumos(25, FontStyle.Bold, HumosTexto);
                _textoPresentacionHumos = CrearEtiquetaHumos(15, FontStyle.Regular, HumosSecundario);
                _textoPresentacionHumos.Padding = new Padding(12, 0, 12, 0);

                var zonaIcono = new Panel {
                    Dock = DockStyle.Fill,
                    BackColor = Color.White,
                    Margin = Padding.Empty
                };
                var circulo = new Panel {
                    BackColor = HumosRosa
                };

                _iconoPresentacionHumos = new IconPictureBox {
                    BackColor = HumosRosa,
                    IconColor = HumosAcentoOscuro,
                    IconChar = IconChar.Car,
                    SizeMode = PictureBoxSizeMode.CenterImage,
                    TabStop = false
                };

                circulo.Controls.Add(_iconoPresentacionHumos);
                zonaIcono.Controls.Add(circulo);

                // Icono proporcionado: nunca se extiende a toda la pantalla.
                void CentrarIcono() {
                    int lado = Math.Max(1, Math.Min(176,
                        Math.Min(zonaIcono.ClientSize.Width, zonaIcono.ClientSize.Height) - 12));
                    circulo.Size = new Size(lado, lado);
                    circulo.Location = new Point(
                        (zonaIcono.ClientSize.Width - lado) / 2,
                        (zonaIcono.ClientSize.Height - lado) / 2);

                    using var camino = new GraphicsPath();
                    camino.AddEllipse(0, 0, lado, lado);
                    var anterior = circulo.Region;
                    circulo.Region = new Region(camino);
                    anterior?.Dispose();

                    int tamIcono = Math.Max(1, Math.Min(100, (int)(lado * 0.64)));
                    _iconoPresentacionHumos.Size = new Size(tamIcono, tamIcono);
                    _iconoPresentacionHumos.Location = new Point(
                        (lado - tamIcono) / 2,
                        (lado - tamIcono) / 2);
                }

                zonaIcono.SizeChanged += (_, _) => CentrarIcono();
                CentrarIcono();

                _indicadoresPresentacionHumos = new FlowLayoutPanel {
                    AutoSize = true,
                    AutoSizeMode = AutoSizeMode.GrowAndShrink,
                    Anchor = AnchorStyles.None,
                    FlowDirection = FlowDirection.LeftToRight,
                    WrapContents = false,
                    Padding = Padding.Empty,
                    Margin = Padding.Empty,
                    BackColor = Color.White
                };

                tarjeta.Controls.Add(_contadorPresentacionHumos, 0, 0);
                tarjeta.Controls.Add(zonaIcono, 0, 1);
                tarjeta.Controls.Add(_tituloPresentacionHumos, 0, 2);
                tarjeta.Controls.Add(_textoPresentacionHumos, 0, 3);
                tarjeta.Controls.Add(_indicadoresPresentacionHumos, 0, 4);
                borde.Controls.Add(tarjeta);
                marco.Controls.Add(borde, 1, 1);
                pnlTrabajo.Controls.Add(marco);
                marco.BringToFront();

                // Conserva el flujo y el evento Click definidos en el Designer.
                btnComenzar.BackColor = HumosAcento;
                btnComenzar.ForeColor = Color.White;
                btnComenzar.FlatStyle = FlatStyle.Flat;
                btnComenzar.FlatAppearance.BorderSize = 0;
                btnComenzar.FlatAppearance.MouseOverBackColor = HumosAcentoOscuro;
                btnComenzar.FlatAppearance.MouseDownBackColor = Color.FromArgb(128, 13, 43);
                btnComenzar.Font = new Font("Segoe UI", 12F, FontStyle.Bold);
                btnComenzar.Cursor = Cursors.Hand;
                btnComenzar.UseVisualStyleBackColor = false;

                _timerPresentacionHumos.Tick += AvanzarPresentacionHumos;
                Load += (_, _) => ActualizarTimerPresentacionHumos();
                VisibleChanged += (_, _) => ActualizarTimerPresentacionHumos();
                HandleCreated += (_, _) => ActualizarTimerPresentacionHumos();
                HandleDestroyed += (_, _) => {
                    if (!_presentacionHumosDispuesta)
                        _timerPresentacionHumos.Stop();
                };
                Disposed += (_, _) => {
                    _presentacionHumosDispuesta = true;
                    _timerPresentacionHumos.Stop();
                    _timerPresentacionHumos.Dispose();
                };

                // Mientras no se conoce si el vehículo tiene SBD, no se presume.
                ConfigurarPresentacionHumos(null);
            } finally {
                pnlTrabajo.ResumeLayout(true);
            }
        }

        private static Label CrearEtiquetaHumos(float puntos, FontStyle estilo, Color color) {
            return new Label {
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleCenter,
                Font = new Font("Segoe UI", puntos, estilo),
                ForeColor = color,
                BackColor = Color.White,
                AutoSize = false,
                Margin = Padding.Empty
            };
        }

        // Opcional: llamar desde LoginForm cuando se conozca el dato real del SBD.
        // null muestra la indicación condicional; false omite el paso del lector.
        public void ConfigurarPresentacionHumos(bool? tieneSbd) {
            if (!_presentacionHumosInicializada || _presentacionHumosDispuesta)
                return;

            _timerPresentacionHumos.Stop();

            _pasosPresentacionHumos = new List<PasoPresentacionHumos> {
                new(IconChar.Car, "Inspección visual de humos",
                    "Prepare el vehículo para efectuar la prueba.")
            };

            if (tieneSbd != false) {
                _pasosPresentacionHumos.Add(new(
                    IconChar.Plug,
                    "Conexión del lector SBD",
                    tieneSbd == true
                        ? "Conecte el lector de diagnóstico al vehículo."
                        : "Si el vehículo cuenta con SBD y corresponde su lectura, conecte el lector de diagnóstico."));
            }

            _pasosPresentacionHumos.AddRange(new[] {
                new PasoPresentacionHumos(IconChar.Key, "Encienda el vehículo",
                    "Mantenga el motor en funcionamiento conforme a las indicaciones de la prueba."),
                new PasoPresentacionHumos(IconChar.Lock, "Asegure el vehículo",
                    "Aplique el freno de estacionamiento. Coloque la transmisión en neutral o P, según corresponda."),
                new PasoPresentacionHumos(IconChar.Stopwatch, "Mantenga 2,500 RPM",
                    "Durante la prueba, mantenga 2,500 ± 250 RPM durante 30 segundos."),
                new PasoPresentacionHumos(IconChar.PowerOff, "Finalice la prueba",
                    "Al concluir la prueba, apague el vehículo y registre si observó humo y su color.")
            });

            _indicePresentacionHumos = 0;
            _presentacionHumosActiva = true;
            MostrarPasoPresentacionHumos();
            ActualizarTimerPresentacionHumos();
        }

        private void AvanzarPresentacionHumos(object? sender, EventArgs e) {
            if (!_presentacionHumosActiva || _pasosPresentacionHumos.Count == 0)
                return;

            _indicePresentacionHumos =
                (_indicePresentacionHumos + 1) % _pasosPresentacionHumos.Count;

            MostrarPasoPresentacionHumos();
        }

        private void MostrarPasoPresentacionHumos() {
            if (_pasosPresentacionHumos.Count == 0 ||
                _iconoPresentacionHumos == null ||
                _contadorPresentacionHumos == null ||
                _tituloPresentacionHumos == null ||
                _textoPresentacionHumos == null ||
                _indicadoresPresentacionHumos == null)
                return;

            var paso = _pasosPresentacionHumos[_indicePresentacionHumos];

            _iconoPresentacionHumos.IconChar = paso.Icono;
            _contadorPresentacionHumos.Text =
                $"INDICACIONES  ·  {_indicePresentacionHumos + 1} DE {_pasosPresentacionHumos.Count}";
            _tituloPresentacionHumos.Text = paso.Titulo;
            _textoPresentacionHumos.Text = paso.Texto;

            var indicadores = _indicadoresPresentacionHumos;
            indicadores.SuspendLayout();
            try {
                while (indicadores.Controls.Count > _pasosPresentacionHumos.Count)
                    indicadores.Controls[indicadores.Controls.Count - 1].Dispose();

                while (indicadores.Controls.Count < _pasosPresentacionHumos.Count) {
                    indicadores.Controls.Add(new Panel {
                        Size = new Size(30, 6),
                        Margin = new Padding(4, 2, 4, 2)
                    });
                }

                for (int i = 0; i < indicadores.Controls.Count; i++) {
                    indicadores.Controls[i].BackColor = i == _indicePresentacionHumos
                        ? HumosAcento
                        : Color.FromArgb(222, 225, 230);
                }
            } finally {
                indicadores.ResumeLayout(true);
            }
        }

        private void ActualizarTimerPresentacionHumos() {
            if (_presentacionHumosDispuesta || !_presentacionHumosInicializada)
                return;

            if (_presentacionHumosActiva && Visible && IsHandleCreated && !Disposing && !IsDisposed)
                _timerPresentacionHumos.Start();
            else
                _timerPresentacionHumos.Stop();
        }

        // Llamar al comenzar la prueba real, antes de la adquisición de datos.
        private void DetenerPresentacionHumos() {
            _presentacionHumosActiva = false;
            if (!_presentacionHumosDispuesta)
                _timerPresentacionHumos.Stop();
        }

        private void btnComenzar_Click(object sender, EventArgs e) {

        }
    }
}
