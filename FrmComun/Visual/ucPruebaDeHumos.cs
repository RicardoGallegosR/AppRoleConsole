using System;
using SQLSIVEV.Infrastructure.Security;
using SQLSIVEV.Infrastructure.Sql;
using SQLSIVEV.Infrastructure.Utils;
using ColorHumo = SQLSIVEV.Domain.Models.ColorHumo;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using FontAwesome.Sharp;
using SQLSIVEV.Infrastructure.Services;
using LecturaHumosModelo = SQLSIVEV.Domain.Models.LecturaHumosDto;
using LectorHumos = SQLSIVEV.Infrastructure.Devices.Obd.Humos;
using LiveChartsCore;
using LiveChartsCore.Defaults;
using LiveChartsCore.Measure;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Extensions;
using LiveChartsCore.SkiaSharpView.Painting;
using LiveChartsCore.SkiaSharpView.VisualElements;
using LiveChartsCore.SkiaSharpView.WinForms;
using SkiaSharp;
using FrmComun.Utils;

namespace FrmComun.Visual {
    public partial class ucPruebaDeHumos : UserControl {
        public VisualRegistroWindows visual;
#if DEBUG
        private readonly bool _simulacionEmulador;
        public bool SimulacionEmulador {
            get => _simulacionEmulador;
            init {
                _simulacionEmulador = value;
                if (value)
                    lblTitulo.Text = "SIMULACIÓN · Prueba de humos (sin registro)";
            }
        }
#endif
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
            _tieneSbdConfigurado = tieneSbd;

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

        private const int RpmMinHumos = LectorHumos.RpmMinima;
        private const int RpmMaxHumos = LectorHumos.RpmMaxima;
        private const int RpmEscalaHumos = 4500;
        private const int SegundosPruebaHumos = LectorHumos.DuracionSegundos;
        private static readonly Color HumosVerde = Color.FromArgb(22, 140, 94);
        private static readonly Color HumosAmbar = Color.FromArgb(176, 112, 24);

        private enum EtapaHumos {
            Presentacion,
            PreparacionLector,
            CuentaRegresiva,
            Medicion,
            Finalizando,
            Cuestionario,
            Guardando,
            Interrumpida
        }

        private EtapaHumos _etapaHumos = EtapaHumos.Presentacion;
        private CancellationTokenSource? _ctsMedicionHumos;
        private long? _inicioMedicionHumos;
        private bool? _tieneSbdConfigurado;
        private bool _manualHumos;
        private bool _puedeReintentarHumos;
        private PieChart? _gaugeMedicionHumos;
        private NeedleVisual? _agujaMedicionHumos;
        private AngularTicksVisual? _marcasMedicionHumos;
        private long? _ultimaLecturaRpm;
        private Label? _lblTituloMedicionHumos;
        private Label? _lblRpmMedicionHumos;
        private Label? _lblEstadoRpmHumos;
        private Label? _lblTiempoHumos;
        private Label? _lblAvanceHumos;
        private BarraTiempoHumos? _barraTiempoHumos;

        // Configurar desde el catálogo de lectores autorizados de la estación.
        // Si no se proporcionan, la clase Humos intentará detectar el COM e
        // informará que no tiene Guid de catálogo; no equivale a autenticación.
        public Guid LectorSbdIdConfigurado { get; set; }
        public string? PuertoSbdConfigurado { get; set; }

        // Se asigna únicamente al concluir el muestreo (o el flujo visual sin SBD).
        // El resultado de humo/color todavía se captura antes del guardado SQL.
        public LecturaHumosModelo? ResultadoHumos { get; private set; }

        // Punto de conexión con el futuro formulario de color de humo.
        // No equivale a aprobar ni guardar la prueba.
        public event EventHandler? TiempoHumosConcluido;

        private async void btnComenzar_Click(object sender, EventArgs e) {
            switch (_etapaHumos) {
                case EtapaHumos.PreparacionLector:
                case EtapaHumos.CuentaRegresiva:
                case EtapaHumos.Medicion:
                    btnComenzar.Enabled = false;
                    _ctsMedicionHumos?.Cancel();
                    return;
                case EtapaHumos.Finalizando:
                    return;
                case EtapaHumos.Cuestionario:
                    await GuardarHumosAsync();
                    return;
                case EtapaHumos.Guardando:
                    return;
                case EtapaHumos.Interrumpida:
                    if (_puedeReintentarHumos) {
                        await EjecutarMedicionHumosAsync();
                        return;
                    }
                    _tcsResultado?.TrySetResult(false);
                    return;
                default:
                    await EjecutarMedicionHumosAsync();
                    return;
            }
        }

        private async Task EjecutarMedicionHumosAsync() {
            DetenerPresentacionHumos();
            _etapaHumos = EtapaHumos.PreparacionLector;
            btnComenzar.Text = "Cancelar";
            btnComenzar.Enabled = true;

            ResultadoHumos = null;
            _puedeReintentarHumos = false;
            _inicioMedicionHumos = null;
            _ultimaLecturaRpm = null;
            _manualHumos = _tieneSbdConfigurado == false;

            using var cts = new CancellationTokenSource();
            _ctsMedicionHumos = cts;
            var ct = cts.Token;

            LectorHumos? lector = null;
            Task<LecturaHumosModelo>? tareaLectura = null;
            bool tiempoCompleto = false;
            string? error = null;

            try {
                if (visual is null)
                    throw new InvalidOperationException("No hay una verificación activa.");

                Guid estacionId = visual.dvar15;
                Guid verificacionId = visual.dvar21;
                if (estacionId == Guid.Empty || verificacionId == Guid.Empty)
                    throw new InvalidOperationException("Estación o verificación inválida.");

                // Un vehículo confirmado sin SBD puede realizar la inspección visual.
                // Un fallo de conexión NO se convierte automáticamente en 'sin SBD'.
                if (!_manualHumos) {
                    MostrarPreparacionLectorHumos();
                    lector = new LectorHumos();

                    // Conservar el mismo COM abierto durante identificación y muestreo.
                    LecturaHumosModelo preparado = await lector.PrepararAsync(
                        estacionId: estacionId,
                        verificacionId: verificacionId,
                        lectorSbdId: LectorSbdIdConfigurado,
                        puerto: PuertoSbdConfigurado,
                        ct: ct);

                    ct.ThrowIfCancellationRequested();

                    if (!preparado.TieneSBD)
                        throw new InvalidOperationException(
                            "El vehículo no respondió válidamente a 0100. Revise la conexión SBD. " +
                            "No se puede afirmar que carece de SBD solo por falta de respuesta.");
                }

                // Cuenta regresiva únicamente después de preparar la sesión.
                _etapaHumos = EtapaHumos.CuentaRegresiva;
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
                CrearVistaMedicionHumos();
                _etapaHumos = EtapaHumos.Medicion;
                MostrarTiempoHumos(0);

                if (_manualHumos) {
                    // Sin SBD confirmado: cronómetro visual, sin inventar lecturas.
                    IniciarRelojMedicionHumos(Stopwatch.GetTimestamp());
                    while (TranscurridoMedicionHumos() < SegundosPruebaHumos) {
                        ct.ThrowIfCancellationRequested();
                        MostrarTiempoHumos(TranscurridoMedicionHumos());
                        await Task.Delay(50, ct);
                    }

                    ct.ThrowIfCancellationRequested();
                    ResultadoHumos = new LecturaHumosModelo {
                        EstacionId = estacionId,
                        VerificacionId = verificacionId,
                        TieneSBD = false
                    };
                    tiempoCompleto = true;
                } else {
                    // Progress<T> se crea en WinForms. El backend ejecuta el COM
                    // en su propio hilo, sin acceso directo a los controles.
                    if (_lblTituloMedicionHumos != null)
                        _lblTituloMedicionHumos.Text = "Acelere hasta 2,500 RPM para iniciar el tiempo.";
                    var inicioMuestreo = new Progress<long>(IniciarRelojMedicionHumos);
                    var rpmProgress = new Progress<short?>(rpm => ActualizarRpmHumos(rpm));

                    // Esperar la última lectura validada antes de abrir el cuestionario.
                    tareaLectura = lector!.SpSetHumosAsync(
                        rpmProgress: rpmProgress,
                        ct: ct,
                        inicioMuestreo: inicioMuestreo);

                    while (!tareaLectura.IsCompleted) {
                        if (ct.IsCancellationRequested || IsDisposed || Disposing) {
                            _etapaHumos = EtapaHumos.Finalizando;
                            if (!IsDisposed && !Disposing) {
                                MostrarFinTiempoHumos(false, null);
                                btnComenzar.Text = "Finalizando...";
                                btnComenzar.Enabled = false;
                            }
                            break; // Esperar el comando pendiente, sin cerrar COM concurrentemente.
                        }

                        if (_inicioMedicionHumos.HasValue) {
                            double segundos = TranscurridoMedicionHumos();
                            MostrarTiempoHumos(segundos);

                            if (segundos >= SegundosPruebaHumos) {
                                _etapaHumos = EtapaHumos.Finalizando;
                                if (_lblTituloMedicionHumos != null)
                                    _lblTituloMedicionHumos.Text = "Mantenga las RPM hasta la indicación de soltar el acelerador.";
                                btnComenzar.Text = "Finalizando...";
                                btnComenzar.Enabled = false;
                                break;
                            }

                            // No dejar visible una lectura antigua como valor actual.
                            if (_ultimaLecturaRpm is long marca &&
                                Stopwatch.GetElapsedTime(marca).TotalSeconds > 3)
                                MostrarRpmNoDisponible("RPM no disponibles");
                        }

                        await Task.Delay(50);
                    }

                    // El objeto contiene la identidad y exclusivamente las muestras reales.
                    // La tarea puede finalizar ligeramente después del cronómetro si hay I/O.
                    LecturaHumosModelo resultado = await tareaLectura;
                    ct.ThrowIfCancellationRequested();

                    if (!resultado.MuestreoCompleto)
                        throw new LectorHumos.MedicionIncompletaException(
                            lector.MotivoIncompleta ?? "La medición quedó incompleta.");
                    ResultadoHumos = resultado;
                    tiempoCompleto = true;
                }

                MostrarTiempoHumos(SegundosPruebaHumos);
            } catch (OperationCanceledException) when (ct.IsCancellationRequested) {
                tiempoCompleto = false;
                ResultadoHumos = null;
                // Cancelar no es concluir ni aprobar.
            } catch (LectorHumos.MedicionIncompletaException ex) {
                tiempoCompleto = false;
                ResultadoHumos = null;
                error = ex.Message;
                _puedeReintentarHumos = true;
                SivevLogger.Warning($"Humos: {error}", SivevOrigen.Humos);
            } catch (Exception ex) {
                tiempoCompleto = false;
                ResultadoHumos = null;
                SivevLogger.Error($"Prueba de humos: {ex}");
                error = "No se pudo completar la prueba. Revise la conexión.";
                // Sin lector creado falta la estación o la verificación: reintentar no lo resuelve.
                _puedeReintentarHumos = lector is not null;
            } finally {
                _etapaHumos = EtapaHumos.Finalizando;

                // Si ocurrió una excepción de interfaz durante el sondeo,
                // cancelar y observar la tarea antes de disponer el puerto.
                if (tareaLectura is not null && !tareaLectura.IsCompleted) {
                    try {
                        cts.Cancel();
                        await tareaLectura;
                    } catch (OperationCanceledException) when (ct.IsCancellationRequested) {
                    } catch (Exception ex) {
                        SivevLogger.Error($"Cierre del lector de humos: {ex}");
                        error ??= "No se pudo finalizar la prueba. Solicite asistencia.";
                    }
                } else if (tareaLectura?.IsFaulted == true) {
                    // Observar excepciones incluso si falló la actualización de UI.
                    _ = tareaLectura.Exception;
                }

                if (lector is not null) {
                    try {
                        await lector.DisposeAsync();
                    } catch (Exception ex) {
                        SivevLogger.Error($"Cierre del lector de humos: {ex}");
                        error ??= "No se pudo finalizar la prueba. Solicite asistencia.";
                        tiempoCompleto = false;
                        ResultadoHumos = null;
                        _puedeReintentarHumos = false; // El puerto pudo quedar ocupado.
                    }
                }

                _ctsMedicionHumos = null;
                if (!IsDisposed && !Disposing) {
                    if (tiempoCompleto && ResultadoHumos is not null) {
                        MostrarCuestionarioHumos();
                        TiempoHumosConcluido?.Invoke(this, EventArgs.Empty);
                    } else {
                        _etapaHumos = EtapaHumos.Interrumpida;
                        MostrarFinTiempoHumos(false, error);
                        btnComenzar.Text = _puedeReintentarHumos ? "Reintentar" : "Volver al inicio";
                        btnComenzar.Enabled = true;
                        if (!string.IsNullOrEmpty(error))
                            Mostrar.Mensaje("Advertencia", error);
                        if (!IsDisposed && !Disposing)
                            btnComenzar.Focus();
                    }
                }
            }
        }

        private readonly List<Button> _opcionesHumos = new();

        protected override void OnVisibleChanged(EventArgs e) {
            base.OnVisibleChanged(e);
            if (Visible && _etapaHumos == EtapaHumos.Presentacion && btnComenzar != null)
                btnComenzar.Focus();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
            if (keyData == Keys.Tab || keyData == (Keys.Shift | Keys.Tab) ||
                keyData == Keys.Left || keyData == Keys.Right || keyData == Keys.Up || keyData == Keys.Down) {
                var orden = new List<Control>();
                foreach (var opcion in _opcionesHumos)
                    if (opcion.CanSelect)
                        orden.Add(opcion);
                if (btnComenzar.CanSelect)
                    orden.Add(btnComenzar);
                if (orden.Count > 0) {
                    bool atras = keyData == (Keys.Shift | Keys.Tab) || keyData == Keys.Left || keyData == Keys.Up;
                    int actual = orden.FindIndex(control => control.Focused);
                    int siguiente = actual < 0 ? (atras ? orden.Count - 1 : 0)
                        : (actual + (atras ? -1 : 1) + orden.Count) % orden.Count;
                    orden[siguiente].Focus();
                }
                return true;
            }
            if (keyData == Keys.Enter) {
                // Mantener Enter pulsado al elegir Sí no debe confirmar también el color.
                if ((msg.LParam.ToInt64() & (1L << 30)) != 0)
                    return true;
                var opcion = _opcionesHumos.Find(control => control.Focused);
                if (opcion != null)
                    opcion.PerformClick();
                else if (btnComenzar.Focused)
                    btnComenzar.PerformClick();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private Label? _estadoGuardado;
        private TableLayoutPanel? _cuestionario;

        private void MostrarCuestionarioHumos() {
            if (ResultadoHumos is not { } lectura)
                return;

            _etapaHumos = EtapaHumos.Cuestionario;
            LimpiarPanelTrabajoHumos();
            pnlFooter.Visible = false;
            btnComenzar.Enabled = false;
            var tarjeta = CrearTarjetaMedicionHumos(5, new[] { 22F, 17F, 18F, 17F, 26F });
            _cuestionario = tarjeta;
            var pregunta = CrearEtiquetaHumos(21F, FontStyle.Bold, HumosTexto);
            pregunta.Text = "¿Observó humo negro o azul de forma continua por más de 10 segundos?";
            var detalle = CrearEtiquetaHumos(18F, FontStyle.Bold, HumosTexto);
            detalle.Text = "¿De qué color era el humo?";
            var estado = CrearEtiquetaHumos(14F, FontStyle.Regular, HumosSecundario);
            _estadoGuardado = estado;
            estado.Text = "Suelte el acelerador. Tab o flechas para moverse · Enter o Espacio para elegir";

            FlowLayoutPanel Fila() => new FlowLayoutPanel {
                Anchor = AnchorStyles.None, AutoSize = true, WrapContents = false
            };
            Button Opcion(string texto) {
                var boton = new Button {
                    TabIndex = _opcionesHumos.Count, Text = texto,
                    Font = new Font("Segoe UI", 15F, FontStyle.Bold), Size = new Size(148, 58),
                    Margin = new Padding(8), FlatStyle = FlatStyle.Flat, ForeColor = HumosAcentoOscuro,
                    FlatAppearance = { BorderColor = HumosAcento }
                };
                boton.Enter += (_, _) => boton.FlatAppearance.BorderSize = 4;
                boton.Leave += (_, _) => boton.FlatAppearance.BorderSize = 1;
                _opcionesHumos.Add(boton);
                return boton;
            }

            var respuestas = Fila();
            var colores = Fila();
            var si = Opcion("Sí");
            var no = Opcion("No");
            respuestas.Controls.AddRange(new Control[] { si, no });
            detalle.Visible = colores.Visible = false;
            async Task RegistrarAsync(ColorHumo tono) {
                if (_etapaHumos != EtapaHumos.Cuestionario)
                    return;
                lectura.TieneHumo = tono != ColorHumo.Ninguno;
                lectura.ColorHumo = tono;
                await GuardarHumosAsync();
            }
            Button? negro = null;
            foreach (var color in Enum.GetValues<ColorHumo>()) {
                if (color == ColorHumo.Ninguno)
                    continue;
                var opcion = Opcion(color.ToString());
                if (color == ColorHumo.Negro)
                    negro = opcion;
                opcion.Click += async (_, _) => await RegistrarAsync(color);
                colores.Controls.Add(opcion);
            }
            si.Click += (_, _) => {
                detalle.Visible = colores.Visible = true;
                negro?.Focus();
            };
            no.Click += async (_, _) => await RegistrarAsync(ColorHumo.Ninguno);
            tarjeta.Controls.Add(pregunta, 0, 0);
            tarjeta.Controls.Add(respuestas, 0, 1);
            tarjeta.Controls.Add(detalle, 0, 2);
            tarjeta.Controls.Add(colores, 0, 3);
            tarjeta.Controls.Add(estado, 0, 4);
            pnlTrabajo.Controls.Add(tarjeta);
            tarjeta.BringToFront();
            si.Focus();
        }

        private async Task GuardarHumosAsync() {
            if (_etapaHumos != EtapaHumos.Cuestionario ||
                ResultadoHumos is not { TieneHumo: bool observado } lectura ||
                observado != (lectura.ColorHumo != ColorHumo.Ninguno) ||
                _cuestionario is null || _estadoGuardado is null)
                return;

            _etapaHumos = EtapaHumos.Guardando;
            btnComenzar.Enabled = _cuestionario.Enabled = false;
            string respuesta = observado ? $"Humo {lectura.ColorHumo.ToString().ToLowerInvariant()}" : "Sin humo";
#if DEBUG
            if (SimulacionEmulador) {
                SivevLogger.Warning($"[DEBUG][EMULADOR] Humos: {respuesta}. Simulación terminada sin guardar en SQL.", SivevOrigen.LectorOBD);
                Mostrar.Mensaje("Informacion", $"SIMULACIÓN · {respuesta}. Prueba terminada sin guardar en SQL.");
                _tcsResultado?.TrySetResult(true);
                return;
            }
#endif
            _estadoGuardado.Text = $"{respuesta} · Guardando la prueba…";
            var v = visual;
            string aviso = "No se pudo confirmar el guardado. Verifique el registro antes de reenviar.";
            try {
                var accesoId = v.dvar20;
                if (accesoId == Guid.Empty || lectura.EstacionId == Guid.Empty || lectura.VerificacionId == Guid.Empty) {
                    aviso = "Falta identificar el acceso, la estación o la verificación.";
                    throw new InvalidOperationException(aviso);
                }
                await using var conn = SqlConnectionFactory.Create(server: v.dvar1, db: v.dvar2,
                    user: v.dvar3, pass: v.dvar4, appName: v.dvar5);
                await conn.OpenAsync();
                using var scope = new AppRoleScope(conn, role: v.dvar17, password: v.dvar16.ToString().ToUpper());
                var resultado = await new SivevRepository().SpAppCapturaInspeccionHumosSBDSetAsync(conn, accesoId, lectura);


                if (resultado.MensajeId != 0 || resultado.ResultadoId < 0 || resultado.Data is null) {
                    var error = await new SivevRepository().MensajeIdSQL(conn, $"Advertencia SpAppCapturaInspeccionHumosSBDSetAsync {resultado.MensajeId}", resultado.MensajeId);
                    aviso += $" Mensaje SQL {resultado.MensajeId}, resultado {resultado.ResultadoId}.";
                    Mostrar.Mensaje("Advertencia", error.Mensaje);
                    throw new InvalidOperationException(aviso);
                }
                Mostrar.Mensaje("Informacion", "AVANCE EL VEHICULO AL ÁREA DE ENTREGA DE RESULTADOS.");
                SivevLogger.Information($"Prueba de humos guardada. LecturaId={resultado.Data}", SivevOrigen.Humos);
            } catch (Exception ex) {
                SivevLogger.Error($"Error al guardar la prueba de humos: {ex}");
                if (!IsDisposed && !Disposing) {
                    _etapaHumos = EtapaHumos.Cuestionario;
                    _estadoGuardado.Text = $"{respuesta} · {aviso}";
                    _estadoGuardado.ForeColor = HumosAcentoOscuro;
                    btnComenzar.Text = "Reintentar";
                    pnlFooter.Visible = true;
                    btnComenzar.Enabled = _cuestionario.Enabled = true;
                    btnComenzar.Focus();
                }
                return;
            }
            _tcsResultado?.TrySetResult(true);
        }

        private void MostrarPreparacionLectorHumos() {
            LimpiarPanelTrabajoHumos();

            var vista = CrearTarjetaMedicionHumos(2, new[] { 45F, 55F });
            var titulo = CrearEtiquetaHumos(23F, FontStyle.Bold, HumosAcentoOscuro);
            titulo.Text = "Preparando la prueba";
            var estado = CrearEtiquetaHumos(15F, FontStyle.Regular, HumosSecundario);
            estado.Text = "Espere la indicación antes de acelerar.";

            vista.Controls.Add(titulo, 0, 0);
            vista.Controls.Add(estado, 0, 1);
            pnlTrabajo.Controls.Add(vista);
            vista.BringToFront();
        }

        private double TranscurridoMedicionHumos() =>
            _inicioMedicionHumos is long marca
                ? Stopwatch.GetElapsedTime(marca).TotalSeconds
                : 0;

        private void IniciarRelojMedicionHumos(long marcaInicio) {
            if (IsDisposed || Disposing || _etapaHumos != EtapaHumos.Medicion)
                return;

            // La marca corresponde al Stopwatch del backend, no al momento de
            // recepción de Progress<T> en el hilo de WinForms.
            _inicioMedicionHumos = marcaInicio;
            if (_lblTituloMedicionHumos is not null)
                _lblTituloMedicionHumos.Text = "¡TIEMPO!  Mantenga 2,500 RPM";

            MostrarTiempoHumos(TranscurridoMedicionHumos());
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
            _lblTituloMedicionHumos.Text = "Preparando medición...";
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
                // LiveChartsCore 2.0.5: crear las marcas y la aguja una sola vez.
                VisualElements = [_marcasMedicionHumos, _agujaMedicionHumos],
                InitialRotation = -225,
                MaxAngle = 270,
                MinValue = 0,
                MaxValue = RpmEscalaHumos,
                LegendPosition = LegendPosition.Hidden
            };

            _lblRpmMedicionHumos = CrearEtiquetaHumos(30F, FontStyle.Bold, HumosTexto);
            _lblRpmMedicionHumos.Text = "— RPM";
            _lblEstadoRpmHumos = CrearEtiquetaHumos(12F, FontStyle.Bold, HumosSecundario);
            _lblEstadoRpmHumos.Text = _manualHumos
                ? "Sin SBD · inspección visual"
                : "Espere un momento";

            tarjetaRpm.Controls.Add(lblTituloRpm, 0, 0);
            tarjetaRpm.Controls.Add(_gaugeMedicionHumos, 0, 1);
            tarjetaRpm.Controls.Add(_lblRpmMedicionHumos, 0, 2);
            tarjetaRpm.Controls.Add(_lblEstadoRpmHumos, 0, 3);
            vista.Controls.Add(tarjetaRpm, 0, 1);

            // Tarjeta derecha: reloj y rango objetivo.
            var tarjetaTiempo = CrearTarjetaMedicionHumos(4, new[] { 16F, 39F, 22F, 23F });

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
            if (IsDisposed || Disposing || _etapaHumos != EtapaHumos.Medicion || TranscurridoMedicionHumos() >= SegundosPruebaHumos)
                return;

            if (!rpm.HasValue || rpm.Value < 0) {
                MostrarRpmNoDisponible("RPM no disponibles");
                return;
            }

            _ultimaLecturaRpm = Stopwatch.GetTimestamp();

            if (_agujaMedicionHumos is null || _gaugeMedicionHumos is null ||
                _marcasMedicionHumos is null || _lblRpmMedicionHumos is null ||
                _lblEstadoRpmHumos is null)
                return;

            // Solo se limita la aguja a la escala gráfica; el valor real NO se recorta.
            _agujaMedicionHumos.Value = Math.Clamp(rpm.Value, 0, RpmEscalaHumos);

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

            // La aguja en reposo NO representa una lectura; la etiqueta muestra —.
            if (_agujaMedicionHumos is not null)
                _agujaMedicionHumos.Value = 0;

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
            string estado = !string.IsNullOrEmpty(error) ? error
                : !completo ? "Prueba interrumpida"
                : ResultadoHumos is null ? "Finalizando prueba…"
                : "Tiempo concluido";
            MostrarRpmNoDisponible(estado);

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
