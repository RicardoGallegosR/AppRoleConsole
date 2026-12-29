using FontAwesome.Sharp;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Extensions;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.VisualElements;
using LiveChartsCore.SkiaSharpView.WinForms;
using SkiaSharp;
using SQLSIVEV.Infrastructure.Services;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace FrmComun.Visual {
    public partial class ucPruebaDeHumos : UserControl {
        public VisualRegistroWindows visual;
        private TaskCompletionSource<bool>? _tcsResultado;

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
            InicializarPresentacionHumos();
            Disposed += (_, _) => _ctsMedicionHumos?.Cancel();
        }

        // Única presentación: se inicializa después del Designer.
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
                    Size = new Size(100, 100),
                    SizeMode = PictureBoxSizeMode.CenterImage,
                    TabStop = false
                };

                circulo.Controls.Add(_iconoPresentacionHumos);
                zonaIcono.Controls.Add(circulo);

                // Icono proporcionado: nunca se extiende a toda la pantalla.
                void CentrarIcono() {
                    int disponible = Math.Min(zonaIcono.ClientSize.Width, zonaIcono.ClientSize.Height);
                    if (disponible < 24)
                        return;

                    int lado = Math.Min(176, disponible - 12);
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
                btnComenzar.Enabled = true;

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
        public Task<bool> EsperarResultadoAsync() {
            _tcsResultado = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously
            );

            return _tcsResultado.Task;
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
            if (!_presentacionHumosInicializada || _presentacionHumosDispuesta ||
                _etapaHumos != EtapaHumos.Presentacion)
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

        #region Cuenta regresiva y medición de humos

        private const int RpmMinHumos = 2250;
        private const int RpmMaxHumos = 2750;
        private const int RpmEscalaHumos = 4500;
        private const int SegundosPruebaHumos = 30;
        private static readonly Color HumosVerde = Color.FromArgb(22, 140, 94);
        private static readonly Color HumosAmbar = Color.FromArgb(176, 112, 24);

        private enum EtapaHumos {
            Presentacion,
            CuentaRegresiva,
            Medicion,
            Finalizando,
            TiempoConcluido,
            Interrumpida
        }

        private EtapaHumos _etapaHumos = EtapaHumos.Presentacion;
        private CancellationTokenSource? _ctsMedicionHumos;
        private Stopwatch? _relojMedicionHumos;
        private PieChart? _gaugeMedicionHumos;
        private NeedleVisual? _agujaMedicionHumos;
        private AngularTicksVisual? _marcasMedicionHumos;
        private bool _agujaMedicionVisible;
        private long? _ultimaLecturaRpm;
        private bool _recibioRpmHumos;
        private Label? _lblTituloMedicionHumos;
        private Label? _lblRpmMedicionHumos;
        private Label? _lblEstadoRpmHumos;
        private Label? _lblTiempoHumos;
        private Label? _lblAvanceHumos;
        private BarraTiempoHumos? _barraTiempoHumos;

        // Enlazar aquí la adquisición SBD real. Se ejecutará fuera del hilo UI.
        // El lector debe estar preparado y respetar el CancellationToken.
        // No abrir/cerrar el puerto para cada lectura.
        public Func<IProgress<int?>, CancellationToken, Task>? LeerRpmHumosAsync { get; set; }

        // Punto de conexión con el futuro formulario de color de humo.
        // No equivale a aprobar ni guardar la prueba.
        public event EventHandler? TiempoHumosConcluido;

        private async void btnComenzar_Click(object sender, EventArgs e) {
            switch (_etapaHumos) {
                case EtapaHumos.CuentaRegresiva:
                case EtapaHumos.Medicion:
                    btnComenzar.Enabled = false;
                    _ctsMedicionHumos?.Cancel();
                    return;
                case EtapaHumos.Finalizando:
                    return;
                case EtapaHumos.TiempoConcluido:
                case EtapaHumos.Interrumpida:
                    // Salida sin almacenar resultados (mientras falta el cuestionario).
                    _tcsResultado?.TrySetResult(false);
                    return;
                default:
                    await EjecutarMedicionHumosAsync();
                    return;
            }
        }

        private async Task EjecutarMedicionHumosAsync() {
            DetenerPresentacionHumos();
            _etapaHumos = EtapaHumos.CuentaRegresiva;
            btnComenzar.Text = "Cancelar";
            btnComenzar.Enabled = true;

            using var cts = new CancellationTokenSource();
            _ctsMedicionHumos = cts;
            var ct = cts.Token;

            CancellationTokenSource? ctsLectura = null;
            Task? tareaLectura = null;
            bool tiempoCompleto = false;
            string? error = null;

            try {
                // 3, 2, 1. Task.Delay no bloquea el hilo de WinForms.
                var lblCuenta = MostrarCuentaRegresivaHumos();
                var relojCuenta = Stopwatch.StartNew();

                while (relojCuenta.Elapsed.TotalSeconds < 3) {
                    ct.ThrowIfCancellationRequested();

                    int restante = Math.Clamp(
                        (int)Math.Ceiling(3 - relojCuenta.Elapsed.TotalSeconds), 1, 3);
                    lblCuenta.Text = restante.ToString();
                    await Task.Delay(40, ct);
                }

                ct.ThrowIfCancellationRequested();

                // Al terminar la cuenta se sustituye toda la vista de trabajo.
                CrearVistaMedicionHumos();
                _etapaHumos = EtapaHumos.Medicion;
                _ultimaLecturaRpm = null;
                _recibioRpmHumos = false;

                // El reloj comienza al mostrar la vista de medición, NO al dar clic.
                _relojMedicionHumos = Stopwatch.StartNew();
                MostrarTiempoHumos(0);

                // Progress<T> se crea en UI: las actualizaciones del gauge son seguras.
                if (LeerRpmHumosAsync is { } fuenteRpm) {
                    ctsLectura = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    ctsLectura.CancelAfter(TimeSpan.FromSeconds(SegundosPruebaHumos));

                    var ctLectura = ctsLectura.Token;
                    var progresoRpm = new Progress<int?>(ActualizarRpmHumos);
                    tareaLectura = Task.Run(() => fuenteRpm(progresoRpm, ctLectura), ctLectura);
                }

                while (_relojMedicionHumos.Elapsed.TotalSeconds < SegundosPruebaHumos) {
                    ct.ThrowIfCancellationRequested();
                    MostrarTiempoHumos(_relojMedicionHumos.Elapsed.TotalSeconds);

                    // Una última lectura antigua no se presenta como RPM actuales.
                    if (_ultimaLecturaRpm is long marca &&
                        Stopwatch.GetElapsedTime(marca).TotalSeconds > 3) {
                        MostrarRpmNoDisponible("Sin lectura reciente");
                    }

                    if (tareaLectura?.IsFaulted == true) {
                        MostrarRpmNoDisponible("Error de lectura SBD");
                    }

                    await Task.Delay(50, ct);
                }

                ct.ThrowIfCancellationRequested();

                tiempoCompleto = true;
                MostrarTiempoHumos(SegundosPruebaHumos);
                _relojMedicionHumos.Stop();
            } catch (OperationCanceledException) when (ct.IsCancellationRequested) {
                // Cancelación explícita o cierre del control; no es aprobación.
            } catch (Exception ex) {
                error = ex.Message;
            } finally {
                _etapaHumos = EtapaHumos.Finalizando;
                _relojMedicionHumos?.Stop();

                // Mostrar el fin de la ventana temporal inmediatamente.
                // El lector puede necesitar unos instantes para terminar su I/O.
                if (!IsDisposed && !Disposing) {
                    MostrarFinTiempoHumos(tiempoCompleto, error);
                    btnComenzar.Text = "Finalizando...";
                    btnComenzar.Enabled = false;
                }

                if (ctsLectura is not null) {
                    try {
                        ctsLectura.Cancel();
                        if (tareaLectura is not null)
                            await tareaLectura;
                    } catch (OperationCanceledException) when (ctsLectura.IsCancellationRequested) {
                        // Final normal de la adquisición tras 30 s o cancelación.
                    } catch (Exception ex) {
                        error ??= ex.Message;
                    } finally {
                        ctsLectura.Dispose();
                    }
                }

                _ctsMedicionHumos = null;
                _etapaHumos = tiempoCompleto
                    ? EtapaHumos.TiempoConcluido
                    : EtapaHumos.Interrumpida;

                if (!IsDisposed && !Disposing) {
                    MostrarFinTiempoHumos(tiempoCompleto, error);
                    // Por ahora esta salida no guarda ni determina un resultado.
                    // Más adelante será reemplazada por la captura de humo/color.
                    btnComenzar.Text = "Salir sin guardar";
                    btnComenzar.Enabled = true;

                    if (tiempoCompleto)
                        TiempoHumosConcluido?.Invoke(this, EventArgs.Empty);
                }
            }
        }

        private void LimpiarPanelTrabajoHumos() {
            // Dispose retira el control de su padre. Se recorre desde el final.
            // No disponer el botón del Designer si está dentro del panel.
            for (int i = pnlTrabajo.Controls.Count - 1; i >= 0; i--) {
                var control = pnlTrabajo.Controls[i];
                if (ReferenceEquals(control, btnComenzar) || control.Contains(btnComenzar))
                    continue;

                control.Dispose();
            }

            pnlTrabajo.BackColor = HumosFondo;
        }

        private Label MostrarCuentaRegresivaHumos() {
            LimpiarPanelTrabajoHumos();

            var vista = new TableLayoutPanel {
                Dock = DockStyle.Fill,
                BackColor = HumosFondo,
                ColumnCount = 3,
                RowCount = 3,
                Margin = Padding.Empty
            };
            vista.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27F));
            vista.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 46F));
            vista.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 27F));
            vista.RowStyles.Add(new RowStyle(SizeType.Percent, 27F));
            vista.RowStyles.Add(new RowStyle(SizeType.Percent, 46F));
            vista.RowStyles.Add(new RowStyle(SizeType.Percent, 27F));

            var tarjeta = new TableLayoutPanel {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                ColumnCount = 1,
                RowCount = 3,
                Padding = new Padding(12)
            };
            tarjeta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            tarjeta.RowStyles.Add(new RowStyle(SizeType.Percent, 28F));
            tarjeta.RowStyles.Add(new RowStyle(SizeType.Percent, 48F));
            tarjeta.RowStyles.Add(new RowStyle(SizeType.Percent, 24F));

            var titulo = CrearEtiquetaHumos(22F, FontStyle.Bold, HumosTexto);
            titulo.Text = "Acelere en";
            var numero = CrearEtiquetaHumos(70F, FontStyle.Bold, HumosAcentoOscuro);
            numero.Text = "3";
            var subtitulo = CrearEtiquetaHumos(14F, FontStyle.Regular, HumosSecundario);
            subtitulo.Text = "Objetivo: 2,500 RPM";

            tarjeta.Controls.Add(titulo, 0, 0);
            tarjeta.Controls.Add(numero, 0, 1);
            tarjeta.Controls.Add(subtitulo, 0, 2);
            vista.Controls.Add(tarjeta, 1, 1);
            pnlTrabajo.Controls.Add(vista);
            vista.BringToFront();

            return numero;
        }

        private void CrearVistaMedicionHumos() {
            LimpiarPanelTrabajoHumos();

            var vista = new TableLayoutPanel {
                Dock = DockStyle.Fill,
                BackColor = HumosFondo,
                ColumnCount = 2,
                RowCount = 3,
                Padding = new Padding(26, 16, 26, 16),
                Margin = Padding.Empty
            };
            vista.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 63F));
            vista.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 37F));
            vista.RowStyles.Add(new RowStyle(SizeType.Percent, 13F));
            vista.RowStyles.Add(new RowStyle(SizeType.Percent, 67F));
            vista.RowStyles.Add(new RowStyle(SizeType.Percent, 20F));

            _lblTituloMedicionHumos = CrearEtiquetaHumos(23F, FontStyle.Bold, HumosTexto);
            _lblTituloMedicionHumos.BackColor = HumosFondo;
            _lblTituloMedicionHumos.Text = "¡TIEMPO!  Mantenga 2,500 RPM";
            vista.Controls.Add(_lblTituloMedicionHumos, 0, 0);
            vista.SetColumnSpan(_lblTituloMedicionHumos, 2);

            // Tarjeta izquierda: tacómetro de 0 a 4,500 RPM.
            var tarjetaRpm = CrearTarjetaMedicionHumos(4, new[] { 11F, 64F, 15F, 10F });
            var lblTituloRpm = CrearEtiquetaHumos(12F, FontStyle.Bold, HumosSecundario);
            lblTituloRpm.Text = "REVOLUCIONES DEL MOTOR";

            _agujaMedicionHumos = new NeedleVisual { Value = 0 };
            _marcasMedicionHumos = new AngularTicksVisual {
                Labeler = valor => $"{valor / 1000:0.#}",
                LabelsSize = 15,
                LabelsOuterOffset = 8,
                OuterOffset = 44,
                TicksLength = 10
            };

            _gaugeMedicionHumos = new PieChart {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                Series = GaugeGenerator.BuildAngularGaugeSections(
                    new GaugeItem(RpmMinHumos,
                        serie => ConfigurarSeccionHumos(serie, new SKColor(185, 195, 207))),
                    new GaugeItem(RpmMaxHumos - RpmMinHumos,
                        serie => ConfigurarSeccionHumos(serie, new SKColor(22, 140, 94))),
                    new GaugeItem(RpmEscalaHumos - RpmMaxHumos,
                        serie => ConfigurarSeccionHumos(serie, new SKColor(216, 15, 59)))),
                // No colocar una aguja ficticia en cero si no hay datos.
                VisualElements = [_marcasMedicionHumos],
                InitialRotation = -225,
                MaxAngle = 270,
                MinValue = 0,
                MaxValue = RpmEscalaHumos,
                LegendPosition = LegendPosition.Hidden
            };
            _agujaMedicionVisible = false;

            _lblRpmMedicionHumos = CrearEtiquetaHumos(30F, FontStyle.Bold, HumosTexto);
            _lblRpmMedicionHumos.Text = "— RPM";
            _lblEstadoRpmHumos = CrearEtiquetaHumos(12F, FontStyle.Bold, HumosSecundario);
            _lblEstadoRpmHumos.Text = LeerRpmHumosAsync is null
                ? "Sin fuente de RPM configurada"
                : "Esperando lectura SBD";

            tarjetaRpm.Controls.Add(lblTituloRpm, 0, 0);
            tarjetaRpm.Controls.Add(_gaugeMedicionHumos, 0, 1);
            tarjetaRpm.Controls.Add(_lblRpmMedicionHumos, 0, 2);
            tarjetaRpm.Controls.Add(_lblEstadoRpmHumos, 0, 3);
            vista.Controls.Add(tarjetaRpm, 0, 1);

            // Tarjeta derecha: reloj y rango objetivo.
            var tarjetaTiempo = CrearTarjetaMedicionHumos(4, new[] { 15F, 39F, 27F, 19F });

            var encabezado = CrearEtiquetaHumos(13F, FontStyle.Bold, HumosSecundario);
            encabezado.Text = "TIEMPO RESTANTE";
            _lblTiempoHumos = CrearEtiquetaHumos(48F, FontStyle.Bold, HumosTexto);
            _lblTiempoHumos.Text = "00:30";

            var objetivo = CrearEtiquetaHumos(22F, FontStyle.Bold, HumosVerde);
            objetivo.Text = "2,500 RPM";
            var tolerancia = CrearEtiquetaHumos(13F, FontStyle.Regular, HumosSecundario);
            tolerancia.Text = "Intervalo objetivo\n2,250 – 2,750 RPM";

            tarjetaTiempo.Controls.Add(encabezado, 0, 0);
            tarjetaTiempo.Controls.Add(_lblTiempoHumos, 0, 1);
            tarjetaTiempo.Controls.Add(objetivo, 0, 2);
            tarjetaTiempo.Controls.Add(tolerancia, 0, 3);
            vista.Controls.Add(tarjetaTiempo, 1, 1);

            // Barra de progreso segmentada: 30 segmentos de un segundo.
            var tarjetaBarra = CrearTarjetaMedicionHumos(2, new[] { 48F, 52F });
            _lblAvanceHumos = CrearEtiquetaHumos(13F, FontStyle.Bold, HumosTexto);
            _lblAvanceHumos.Text = "0 de 30 segundos transcurridos";

            _barraTiempoHumos = new BarraTiempoHumos {
                Dock = DockStyle.Fill,
                Margin = new Padding(12, 3, 12, 8),
                BackColor = Color.White
            };

            tarjetaBarra.Controls.Add(_lblAvanceHumos, 0, 0);
            tarjetaBarra.Controls.Add(_barraTiempoHumos, 0, 1);
            vista.Controls.Add(tarjetaBarra, 0, 2);
            vista.SetColumnSpan(tarjetaBarra, 2);

            pnlTrabajo.Controls.Add(vista);
            vista.BringToFront();
        }

        private static TableLayoutPanel CrearTarjetaMedicionHumos(int filas, float[] porcentajes) {
            var tarjeta = new TableLayoutPanel {
                Dock = DockStyle.Fill,
                BackColor = Color.White,
                ColumnCount = 1,
                RowCount = filas,
                Margin = new Padding(7),
                Padding = new Padding(14, 8, 14, 8)
            };
            tarjeta.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            foreach (float porcentaje in porcentajes)
                tarjeta.RowStyles.Add(new RowStyle(SizeType.Percent, porcentaje));
            return tarjeta;
        }

        private static void ConfigurarSeccionHumos(PieSeries<ObservableValue> serie, SKColor color) {
            serie.OuterRadiusOffset = 48;
            serie.MaxRadialColumnWidth = 22;
            serie.CornerRadius = 0;
            serie.Fill = new SolidColorPaint(color);
        }

        // Se invoca en el hilo UI a través de Progress<int?>.
        private void ActualizarRpmHumos(int? rpm) {
            if (IsDisposed || Disposing || _etapaHumos != EtapaHumos.Medicion ||
                _relojMedicionHumos is null ||
                _relojMedicionHumos.Elapsed.TotalSeconds >= SegundosPruebaHumos)
                return;

            if (!rpm.HasValue || rpm.Value < 0) {
                MostrarRpmNoDisponible("Sin lectura SBD");
                return;
            }

            _ultimaLecturaRpm = Stopwatch.GetTimestamp();
            _recibioRpmHumos = true;

            if (_agujaMedicionHumos is null || _gaugeMedicionHumos is null ||
                _marcasMedicionHumos is null || _lblRpmMedicionHumos is null ||
                _lblEstadoRpmHumos is null)
                return;

            // Solo se limita la aguja a la escala gráfica; el valor real NO se recorta.
            _agujaMedicionHumos.Value = Math.Clamp(rpm.Value, 0, RpmEscalaHumos);
            if (!_agujaMedicionVisible) {
                _gaugeMedicionHumos.VisualElements = [_marcasMedicionHumos, _agujaMedicionHumos];
                _agujaMedicionVisible = true;
            }

            _lblRpmMedicionHumos.Text = $"{rpm.Value:N0} RPM";
            if (rpm.Value < RpmMinHumos) {
                _lblEstadoRpmHumos.Text = "Por debajo del intervalo";
                _lblEstadoRpmHumos.ForeColor = HumosAmbar;
            } else if (rpm.Value > RpmMaxHumos) {
                _lblEstadoRpmHumos.Text = "Por encima del intervalo";
                _lblEstadoRpmHumos.ForeColor = HumosAcentoOscuro;
            } else {
                _lblEstadoRpmHumos.Text = "Dentro del intervalo";
                _lblEstadoRpmHumos.ForeColor = HumosVerde;
            }
        }

        private void MostrarRpmNoDisponible(string mensaje) {
            _ultimaLecturaRpm = null;

            if (_gaugeMedicionHumos is not null && _marcasMedicionHumos is not null &&
                _agujaMedicionVisible) {
                _gaugeMedicionHumos.VisualElements = [_marcasMedicionHumos];
                _agujaMedicionVisible = false;
            }

            if (_lblRpmMedicionHumos is not null)
                _lblRpmMedicionHumos.Text = "— RPM";

            if (_lblEstadoRpmHumos is not null) {
                _lblEstadoRpmHumos.Text = mensaje;
                _lblEstadoRpmHumos.ForeColor = HumosSecundario;
            }
        }

        private void MostrarTiempoHumos(double transcurrido) {
            double segundos = Math.Clamp(transcurrido, 0, SegundosPruebaHumos);
            int restantes = (int)Math.Ceiling(SegundosPruebaHumos - segundos);

            if (_lblTiempoHumos is not null)
                _lblTiempoHumos.Text = $"00:{restantes:00}";

            if (_lblAvanceHumos is not null)
                _lblAvanceHumos.Text = $"{(int)Math.Floor(segundos)} de {SegundosPruebaHumos} segundos transcurridos";

            if (_barraTiempoHumos is not null)
                _barraTiempoHumos.Proporcion = segundos / SegundosPruebaHumos;
        }

        private void MostrarFinTiempoHumos(bool completo, string? error) {
            if (IsDisposed || Disposing)
                return;

            string titulo = completo
                ? "Tiempo concluido · Suelte el acelerador"
                : "Prueba interrumpida · Suelte el acelerador";

            if (_lblTituloMedicionHumos is null || _lblTituloMedicionHumos.IsDisposed) {
                // Cancelación durante la cuenta regresiva o error al construir la vista.
                LimpiarPanelTrabajoHumos();
                var aviso = CrearEtiquetaHumos(22F, FontStyle.Bold, HumosTexto);
                aviso.BackColor = HumosFondo;
                aviso.Text = titulo + (string.IsNullOrEmpty(error) ? "" : $"\n{error}");
                pnlTrabajo.Controls.Add(aviso);
                aviso.BringToFront();
                return;
            }

            // Al terminar no se muestra la última lectura como si continuara siendo actual.
            _lblTituloMedicionHumos.Text = titulo;
            MostrarRpmNoDisponible(!string.IsNullOrEmpty(error)
                ? $"Lectura SBD: {error}"
                : (_recibioRpmHumos ? "Adquisición finalizada" : "Sin lecturas SBD recibidas"));

            if (completo)
                MostrarTiempoHumos(SegundosPruebaHumos);
        }

        // Barra dibujada por WinForms: no necesita un paquete adicional.
        private sealed class BarraTiempoHumos : Control {
            private double _proporcion;

            public BarraTiempoHumos() {
                DoubleBuffered = true;
                SetStyle(ControlStyles.ResizeRedraw, true);
            }

            public double Proporcion {
                get => _proporcion;
                set {
                    _proporcion = Math.Clamp(value, 0, 1);
                    Invalidate();
                }
            }

            protected override void OnPaint(PaintEventArgs e) {
                base.OnPaint(e);

                const int segmentos = SegundosPruebaHumos;
                float ancho = ClientSize.Width;
                float altura = Math.Min(22F, ClientSize.Height);
                if (ancho <= 1 || altura <= 1)
                    return;

                float separacion = Math.Min(4F, ancho / (segmentos * 4F));
                float anchoSegmento = (ancho - (segmentos - 1) * separacion) / segmentos;
                float y = (ClientSize.Height - altura) / 2F;

                using var fondo = new SolidBrush(Color.FromArgb(229, 231, 235));
                using var activo = new SolidBrush(HumosAcento);

                for (int i = 0; i < segmentos; i++) {
                    float x = i * (anchoSegmento + separacion);
                    e.Graphics.FillRectangle(fondo, x, y, anchoSegmento, altura);
                    float avance = (float)Math.Clamp(_proporcion * segmentos - i, 0, 1);
                    if (avance > 0)
                        e.Graphics.FillRectangle(activo, x, y, anchoSegmento * avance, altura);
                }
            }
        }

        #endregion
    }
}
