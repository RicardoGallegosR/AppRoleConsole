using Apps_Visual.ObdAppGUI.Views;
using Apps_Visual.UI.Theme;
using DPFP_SMA.Forms.Comun;
using FrmComun.Login;
using FrmComun.Utils;
using FrmComun.Visual;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;
using Microsoft.VisualBasic.Devices;
using Serilog;
using Serilog.Exceptions;
using SQLSIVEV.Comun;
using SQLSIVEV.Domain.Models;
using SQLSIVEV.Infrastructure.Config;
using SQLSIVEV.Infrastructure.Config.Estaciones;
using SQLSIVEV.Infrastructure.Security;
using SQLSIVEV.Infrastructure.Services;
using SQLSIVEV.Infrastructure.Sql;
using SQLSIVEV.Infrastructure.Sql.Vicente;
using SQLSIVEV.Infrastructure.Utils;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Windows.Media;
using System.Windows.Media.Media3D;
using static SQLSIVEV.Domain.Models.SpAppProgramOnResult;
using static SQLSIVEV.Infrastructure.Config.AppConfig;
using static System.Windows.Forms.VisualStyles.VisualStyleElement;
using static System.Windows.Forms.VisualStyles.VisualStyleElement.Window;

//using DPFP_SMA.Models;


namespace Apps_Visual.ObdAppGUI {

    public partial class frmBASE : Form {
        #region Variables para funcionamiento

        private DPFP_SMA.Models.VisualRegistroWindows Visual_48;
        private SQLSIVEV.Infrastructure.Services.VisualRegistroWindows Visual_Core;
        private readonly RegistroCrypto _reg = new();
        private System.Windows.Forms.Timer _timerHora;

        private string _placa = string.Empty;
        private Guid _verificacionId = Guid.Empty;
        private bool _cerrandoAplicacion = false;
        private bool _cerrando;
        private Guid _AccesoIdObtenido = Guid.Empty;
        private bool _RealizarPruebaOBD = false;
        private readonly AplicacionLifecycleService _cicloVida;

        private TaskCompletionSource<bool>? _tcsAcceso;
        private readonly SivevConnectionFactory _sql;

        private frmAuth frmcredenciales;
        private VerificationForm frmverification;
        private frmCapturaVisual CapturaVisual;
        private frmOBD PruebaOBD;
        private OBDII _OBDII;
        private ucPruebaDeHumos _Humos; 
        private bool _bitacoraFinalizada = false;
        //private const string RegistryPath = @"SOFTWARE\Servicios\Security";
        private const string RegistryPathVisual = @"SOFTWARE\VISUAL";
        //private System.Windows.Forms.Timer? _timerHora;
        private string _versionTexto = "vDESCONOCIDA";
        #endregion
        private readonly BarraLateral _barraLateral;

        // Contenedor permanente registrado en BarraLateral. En él se alojan
        // temporalmente los controles de los formularios antiguos.
        private readonly UserControl _vistaFlujoVisual = new() {
            Dock = DockStyle.Fill,
            Margin = new Padding(0),
            Padding = new Padding(0)
        };


        #region inicio
        public frmBASE() {

            InitializeComponent();
            msVisual.Enabled = false;
            msApagar.Enabled = false;

            _barraLateral = new BarraLateral(
                flpVistasAbiertas,
                splitPrincipal.Panel2
            );
            LecturaRegedit();
            #region Configuración de SQL
            SqlConnectionStringBuilder csb = new() {
                DataSource = Visual_Core.dvar1,
                InitialCatalog =  Visual_Core.dvar2,

                // Autenticación SQL
                //*
                UserID = Visual_Core.dvar3,
                Password = Visual_Core.dvar4,
                IntegratedSecurity = false,
                //*/
                // Autenticación de Windows
                //IntegratedSecurity = true,


                // TLS
                Encrypt = false,
                TrustServerCertificate = true,
                PersistSecurityInfo = false,

                // Identificación de la aplicación en SQL Server
                ApplicationName = Visual_Core.dvar5,

                // Pooling
                Pooling = true,
                MinPoolSize = 0,
                MaxPoolSize = 100,
                ConnectTimeout = 15,
                LoadBalanceTimeout = 0,

                MultipleActiveResultSets = false
            };
            _sql = new SivevConnectionFactory(
                csb.ConnectionString
            );
            #endregion

            #region Variables de configuración del centro
            _cicloVida = new AplicacionLifecycleService(
                _sql,
                Visual_Core.dvar6,
                Visual_Core.dvar7.ToString().ToUpper(),
                Visual_Core.dvar15,
                Visual_Core.dvar12,
                Visual_Core.dvar8,
                SivevOrigen.Visual
            );

            _cicloVida.AppRoleObtenido += (password, role) => {
                Visual_Core.dvar16 = password;
                Visual_Core.dvar17 = role;
            };
            #endregion
            this.Load += async (_, __) => {
                await Task.Delay(200);
                if (LecturaRegedit()) {
                    BloquearEstacionRegEdit();
                } else {
                    if (!await SpAppRollClaveGet()) {
                        BloquearEstacionSqlTest();
                    } else {
                        SivevLogger.Information("Se ha revisado el registro de windows y las configuraciones son correctas, problemas por aqui no son :)");
                        // Inicia Bitacora de Aplicaciones 
                        await IniciaBiatcoraAplicaciones(Visual_Core);
                        msVisual?.Select();
                        //btnInspecionVisual.Focus();
                        _barraLateral.CrearCabecera(
                            Visual_Core.dvar30.ToString(), "VISUAL", () => {
                                // No cambiar de vista al pulsar la cabecera mientras
                                // una inspección mantiene el menú deshabilitado.
                                if (msVisual.Enabled)
                                    pnlHome();
                            });
                        pnlHome();
                    }
                }
            };

        }
        #endregion



        private async Task<SpAppProgramOnResult> IniciaBiatcoraAplicaciones(VisualRegistroWindows V, CancellationToken ct = default) {
            int _mensaje = 100;
            short _resultado = 0;
            Guid _AccesoSql = Guid.Empty;
            var repo = new SivevRepository();

            try {
                using var connApp = SqlConnectionFactory.Create( server: V.dvar1, db: V.dvar2, user: V.dvar3, pass: V.dvar4, appName: V.dvar5);
                await connApp.OpenAsync(ct);
                using (var scope = new AppRoleScope(connApp, role: V.dvar17, password: V.dvar16.ToString().ToUpper())) {
                    var rinicial = await repo.SpAppProgramOn(conn:connApp, estacionId: V.dvar15);
                    _resultado = rinicial.Resultado;
                    _mensaje = rinicial.MensajeId;

                    if (_mensaje != 0) {
                        var error = await repo.PrintIfMsgAsync(connApp, $"frmLogin.IniciaBiatcoraAplicaciones", _mensaje);
                        var bitacora = NuevaBitacora( V, descripcion: $"{error.Mensaje}", codigoSql: _mensaje, codigo: 0);
                        await repo.SpSpAppBitacoraErroresSetAsync(V, bitacora, ct);
                        MostrarMensaje($"{error.Mensaje}");
                    }
                }
            } catch (Exception e) {
                try {
                    var bitacora = NuevaBitacora( V, descripcion: e.ToString(), codigoSql: 0, codigo: e.HResult);
                    await repo.SpSpAppBitacoraErroresSetAsync(V, bitacora, ct);
                } catch (Exception logEx) {
                    SivevLogger.Error($"Falló la bitácora en IniciaBiatcoraAplicaciones: {logEx.Message}");
                }
                MostrarMensaje($"Error en IniciaBiatcoraAplicaciones: {e.Message}");
            }
            return new SpAppProgramOnResult {
                MensajeId = _mensaje,
                Resultado = _resultado,
            };
        }

        private async Task<SpAppProgramOffResult> FinalizaBiatcoraAplicaciones(VisualRegistroWindows V, CancellationToken ct = default) {
            int _mensaje = 100;
            short _resultado = 0;
            Guid _AccesoSql = Guid.Empty;
            var repo = new SivevRepository();

            try {
                using var connApp = SqlConnectionFactory.Create( server: V.dvar1, db: V.dvar2, user: V.dvar3, pass: V.dvar4, appName: V.dvar5);
                await connApp.OpenAsync(ct);
                using (var scope = new AppRoleScope(connApp, role: V.dvar17, password: V.dvar16.ToString().ToUpper())) {
                    var rinicial = await repo.SpAppProgramOff(conn:connApp, estacionId: V.dvar15);
                    _resultado = rinicial.Resultado;
                    _mensaje = rinicial.MensajeId;

                    if (_mensaje != 0) {
                        var error = await repo.PrintIfMsgAsync(connApp, $"frmLogin.FinalizaBitacorasAplicaciones", _mensaje);
                        var bitacora = NuevaBitacora( V, descripcion: $"{error.Mensaje}", codigoSql: _mensaje, codigo: 0);
                        await repo.SpSpAppBitacoraErroresSetAsync(V, bitacora, ct);
                        MostrarMensaje($"{error.Mensaje}");
                    }
                }
            } catch (Exception e) {
                try {
                    var bitacora = NuevaBitacora( V, descripcion: e.ToString(), codigoSql: 0, codigo: e.HResult);
                    await repo.SpSpAppBitacoraErroresSetAsync(V, bitacora, ct);
                } catch (Exception logEx) {
                    SivevLogger.Error($"Falló la bitácora en FinalizaBiatcoraAplicaciones: {logEx.Message}");
                }
                MostrarMensaje($"Error en FinalizaBiatcoraAplicaciones: {e.Message}");
            }
            return new SpAppProgramOffResult {
                MensajeId = _mensaje,
                Resultado = _resultado,
            };
        }





        #region SpAppRollClaveGet
        private async Task<bool> SpAppRollClaveGet() {
            try {
                await using var conn = SqlConnectionFactory.Create(
                    server:     Visual_Core.dvar1,
                    db:         Visual_Core.dvar2,
                    user:       Visual_Core.dvar3,
                    pass:       Visual_Core.dvar4,
                    appName:    Visual_Core.dvar5
                );
                await conn.OpenAsync();

                using (var scope = new AppRoleScope(conn, Visual_Core.dvar6, Visual_Core.dvar7.ToString().ToUpper())) {
                    var repo = new SivevRepository();
                    var r = repo.SpAppRollClaveGet(conn);
                    var MensajesSQL = await  repo.PrintIfMsgAsync(conn, "Fallo en SpAppRollClaveGet", r.MensajeId);
                    if (r.MensajeId != 0) {
                        SivevLogger.Error($"Error frmBASE.SpAppRollClaveGet en MensajeId {MensajesSQL.ToString()}");
                        using (var dlg = new frmMensajes($"Error frmBASE.SpAppRollClaveGet en MensajeId {MensajesSQL.ToString()}")) {
                            dlg.StartPosition = FormStartPosition.CenterParent;
                            dlg.TopMost = true;
                            dlg.ShowDialog(this);
                        }
                        return false;
                    }
                    Visual_Core.dvar16 = Guid.Parse((r.ClaveAcceso ?? "").Reverse().ToArray());
                    Visual_Core.dvar17 = r.FuncionAplicacion;

                    SivevLogger.Information($"Valores regresados {Visual_Core.dvar17}");
                }



                return true;
            } catch (SqlException ex) {
                SivevLogger.Error($"Fallo de conexión a SQL {ex.Message}");
                using (var dlg = new frmMensajes($"Fallo de conexión a SQL {ex.Message}")) {
                    dlg.StartPosition = FormStartPosition.CenterParent;
                    dlg.TopMost = true;
                    dlg.ShowDialog(this);
                }
                return false;
            }
        }

        #region BloquearEstacionSqlTest
        //*
        private void BloquearEstacionSqlTest() {

            msVisual.Enabled = false;
            msVisual.Visible = false;

            msApagar.Enabled = true;
            msApagar.Visible = true;
            msApagar.Select();
            //msApagar.Focus();
            //btnInspecionVisual.ForeColor = AppColors.BloqueoPorSQLTexto;
            /*
            pnlLateralIzquierdoCentral.BackColor = AppColors.BloqueoPorSQLPanel;
            pnlLateralIzquierdoAbajo.BackColor = AppColors.BloqueoPorSQLPanel;
            msApagar.ForeColor = AppColors.BloqueoPorSQLTexto;


            pnlSeparadorFooterGrimsonI.BackColor = AppColors.BloqueoPorSQLPanel;
            pnlSeparadorFooterGrimsonII.BackColor = AppColors.BloqueoPorSQLPanel;

            pnlSeparadorFooterAmarillo.BackColor = AppColors.BloqueoPorSqlPanelSecundario;

            lblCDMX.ForeColor = AppColors.BloqueoPorSQLTexto;
            lblDGCA.ForeColor = AppColors.BloqueoPorSQLTexto;


            lblSEDEMAFooter.ForeColor = AppColors.BloqueoPorSQLTexto;
            lblVerificaciónVehicularFoother.ForeColor = AppColors.BloqueoPorSQLTexto;
            lblGobiernoDeLa.ForeColor = AppColors.BloqueoPorSQLTexto;
            */
        }
        //*/
        #endregion

        #endregion

        #region Regedit
        private bool LecturaRegedit() {
            bool vacio(string s) => string.IsNullOrWhiteSpace(s);
            var lector = new GuardarWinRarConf();
            lector.Cargar();
            var conf = lector.GetConfig();
            CryptoHelper.Configurar(conf, "VISUAL");


            Visual_Core = new VisualRegistroWindows {
                dvar1 = Leer("Server"),
                dvar2 = Leer("Database"),
                dvar3 = Leer("User"),
                dvar4 = Leer("Password"),
                dvar5 = Leer("AppName"),
                dvar6 = Leer("AppRole"),
                dvar7 = LeerGuid("AppRolePassword"),
                dvar8 = LeerShort("OpcionMenuId", 0),
                dvar9 = LeerBool("Relleno", false),
                dvar10 = Leer("UsuarioLinea"),
                dvar11 = Leer("Ip"),
                dvar12 = LeerShort("Centro", 0),
                dvar13 = Leer("ServidorVersionesControlador"),
                dvar14 = Leer("url"),
                dvar15 = LeerGuid("EstacionId"),
                dvar26 = LeerBool("v26"),
                dvar30 = Leer("Centro")

            };

            //*
            SivevLogger.Information(
                $"|| Lectura de REGEDIT " +
                $"|| SERVER: {Visual_Core.dvar1}, " +
                $"|| DB: {Visual_Core.dvar2}, " +
                $"|| SQL_USER: {Visual_Core.dvar3}, " +
                $"|| APPNAME: {Visual_Core.dvar5}, " +
                $"|| APPROLE: {Visual_Core.dvar6}, " +
                $"|| RollAcceso: {Visual_Core.dvar7}, " +
                $"|| opcionMenu: {Visual_Core.dvar8}, " +
                $"|| estacionId: {Visual_Core.dvar15}, " +
                //$"|| v25: {Visual_Core.dvar25} " +
                ""
            );
            //MostrarMensaje($"v26: {Visual_Core.dvar26}, v27: {Visual_Core.dvar27}, v28: {Visual_Core.dvar28}");
            //MostrarMensaje($"v25: {Visual_Core.dvar25}, v26: {Visual_Core.dvar26}, v27: {Visual_Core.dvar27}, v28: {Visual_Core.dvar28}");
            //*/
            return vacio(Visual_Core.dvar1)
                 || vacio(Visual_Core.dvar2)
                 || vacio(Visual_Core.dvar3)
                 || vacio(Visual_Core.dvar4)
                 || vacio(Visual_Core.dvar5)
                 || vacio(Visual_Core.dvar6)
                 || vacio(Visual_Core.dvar15.ToString())
                 || Visual_Core.dvar8 <= 0;
        }

        private void BloquearEstacionRegEdit() {
            SivevLogger.Error("Estación no configurada");
            splitPrincipal.Panel1.BackColor = AppColors.BloqueoPorRegEditPanel;
            msVisual.Enabled = false;
            msVisual.Visible = false;
            msApagar.Enabled = true;
            msApagar.Visible = true;
            msApagar.ForeColor = AppColors.BloqueoPorRegEditTexto;

            /*
            pnlSeparadorFooterGrimsonI.BackColor = AppColors.BloqueoPorRegEditTexto;
            pnlSeparadorFooterGrimsonII.BackColor = AppColors.BloqueoPorRegEditTexto;

            pnlSeparadorFooterAmarillo.BackColor = AppColors.BloqueoPorRegEditPanelSecundario;

            lblCDMX.ForeColor = AppColors.BloqueoPorRegEditTexto;
            lblDGCA.ForeColor = AppColors.BloqueoPorRegEditTexto;

            lblSEDEMAFooter.ForeColor = AppColors.BloqueoPorRegEditTexto;
            lblVerificaciónVehicularFoother.ForeColor = AppColors.BloqueoPorRegEditTexto;
            lblGobiernoDeLa.ForeColor = AppColors.BloqueoPorRegEditTexto;
            */
            using (var dlg = new frmMensajes("Estación no configurada\n Contactar a Calidad del Aire")) {
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.TopMost = true;
                dlg.ShowDialog(this);
            }



        }
        #endregion

        #region Navegación
        private void pnlHome() {
            SivevLogger.Information("Mostrando Home de VISUAL.");

            // Home ya es UserControl. BarraLateral lo crea y lo recupera por clave.
            // No eliminar ni disponer los controles de splitPrincipal.Panel2.
            _barraLateral.MostrarVista("Home", "Home", () => new Views.Home(), mostrarEnMenu: false);

            msVisual.Enabled = true;
            msVisual.Visible = true;
            msVisual.Owner?.Focus();
            msVisual.Select();

            msApagar.Enabled = true;
            msApagar.Visible = true;
        }

        private void MostrarFlujoVisual() {
            _barraLateral.MostrarVista("FlujoVisual", "Inspección visual", () => _vistaFlujoVisual, mostrarEnMenu: false);
        }

        private void LimpiarContenidoFlujo() {
            // Dispose puede retirar el control de su padre. Enumerar una copia.
            foreach (Control control in _vistaFlujoVisual.Controls.Cast<Control>().ToArray())
                control.Dispose();
        }

        private void MostrarContenidoFlujo(Control control) {
            LimpiarContenidoFlujo();
            control.Dock = DockStyle.Fill;
            _vistaFlujoVisual.Controls.Add(control);
        }
        #endregion

        #region Inicio de inspeccion visual
        private async void LoginForm_Load(object sender, EventArgs e) {
            bool matarExplorer = false;
            if (matarExplorer) {
                foreach (var proc in Process.GetProcessesByName("explorer"))
                    proc.Kill();
            }
        }
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData) {
            if (keyData == (Keys.Alt | Keys.F4))
                return true;

            if (keyData == Keys.Escape && Visual_Core.dvar20 != Guid.Empty) {
                BeginInvoke(new Action(async () => {
                    var frmEscape = new frmEscape(visual: Visual_Core);
                    frmEscape.Show();
                    bool ok = await frmEscape.EsperarResultadoAsync();
                    if (!frmEscape.IsDisposed)
                        frmEscape.Close();
                    if (ok) {
                        // Se conserva el flujo de frmEscape del código original.
                        // Pendiente: coordinar la cancelación de las tareas
                        // EsperarResultadoAsync con frmCapturaVisual y OBDII.
                        _vistaFlujoVisual.Controls.Clear();
                        pnlHome();


                        msVisual.Enabled = true;
                        msVisual.Visible = true;
                        msVisual?.Select();
                        //msVisual.Focus();

                        msApagar.Enabled = true;
                        msApagar.Visible = true;

                        if (PruebaOBD != null && !PruebaOBD.IsDisposed) {
                            PruebaOBD.Parent?.Controls.Remove(PruebaOBD); // opcional pero recomendable si estaba embebido
                            PruebaOBD.Controls.Clear();
                            PruebaOBD.Dispose();
                        }
                        PruebaOBD = null;
                        if (CapturaVisual != null && !CapturaVisual.IsDisposed) {
                            CapturaVisual.Parent?.Controls.Remove(CapturaVisual);
                            CapturaVisual.Controls.Clear();
                            CapturaVisual.Dispose();
                        }
                        CapturaVisual = null;
                    }
                }));

                return true; // consumimos Escape
            }

            return base.ProcessCmdKey(ref msg, keyData);
        }

        #endregion

        private async void btnInspecionVisual_Click(object sender, EventArgs e) {

        }


        #region Credenciales :D

        private async Task<bool> ValidaCredencial() {
            SivevLogger.Information("Inicializa ValidaCredencial()");
            var tcs = new TaskCompletionSource<bool>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            _tcsAcceso = tcs;

            var credenciales = new frmAuth();
            frmcredenciales = credenciales;

            try {
                credenciales.AccesoObtenido += Frmcredenciales_AccesoObtenido;
                credenciales.panelX = _vistaFlujoVisual.ClientSize.Width;
                credenciales.panelY = _vistaFlujoVisual.ClientSize.Height;
                credenciales.InicializarTamanoYFuente();
                credenciales._Visual = Visual_Core;

                MostrarContenidoFlujo(credenciales.GetPanel());
                _vistaFlujoVisual.Select();

                _vistaFlujoVisual.BeginInvoke(new Action(() => {
                    if (!credenciales.IsDisposed)
                        credenciales.txbCredencial?.Focus();
                }));

                return await tcs.Task;
            } finally {
                credenciales.AccesoObtenido -= Frmcredenciales_AccesoObtenido;
                _tcsAcceso = null;
                LimpiarContenidoFlujo();
                credenciales.Dispose();
                frmcredenciales = null;
            }
        }
        #endregion

        #region Prueba Visual

        private async Task<bool> ListadoVisual() {
            _placa = string.Empty;
            _verificacionId = Guid.Empty;
            _RealizarPruebaOBD = false;

            SivevLogger.Information($"Entra a listado Visual con el Acceso: {Visual_Core.dvar20.ToString().ToUpper()}");
            LimpiarContenidoFlujo();


            if (CapturaVisual == null || CapturaVisual.IsDisposed) {
                CapturaVisual = new frmCapturaVisual();
                CapturaVisual.lblTitulo.Focus();
                SivevLogger.Information("Inicializa los SetCallbacks");
                CapturaVisual.SetCallbacks(
                    placa => { _placa = placa; },
                    verId => { _verificacionId = verId; },
                    pasaObd => { _RealizarPruebaOBD = pasaObd; }
                );
            }
            CapturaVisual.panelX = _vistaFlujoVisual.Width;
            CapturaVisual.panelY = _vistaFlujoVisual.Height;
            CapturaVisual.InicializarTamanoYFuente();
            CapturaVisual._Visual = Visual_Core;

            MostrarContenidoFlujo(CapturaVisual.GetPanel());
            bool VerificacionesDisponibles = await CapturaVisual.InicializarAsync();

            if (!VerificacionesDisponibles) {
                LimpiarContenidoFlujo();
                CapturaVisual.Dispose();
                CapturaVisual = null;
                if (CapturaVisual == null || CapturaVisual.IsDisposed) {
                    pnlHome();

                    msVisual.Enabled = true;
                    msVisual.Visible = true;
                    msApagar.Enabled = true;
                    msApagar.Visible = true;
                    msVisual?.Select();
                    //msVisual.Focus();
                }
                return false;
            }
            _vistaFlujoVisual.BeginInvoke(new Action(() => {
                try {
                    CapturaVisual.lblTitulo?.Select();
                    CapturaVisual.lblTitulo?.Focus();
                    SivevLogger.Information("Focus aplicado a txbCredencial");
                } catch (Exception ex) {
                    SivevLogger.Error($"No se pudo aplicar focus a txbCredencial {ex}");
                }
            }));
            bool ok = await CapturaVisual.EsperarResultadoAsync();
            Visual_Core.dvar19 = _placa;
            Visual_Core.dvar21 = _verificacionId;

            if (!_RealizarPruebaOBD) {
                LimpiarContenidoFlujo();
                CapturaVisual.Dispose();
                CapturaVisual = null;
                if (CapturaVisual == null || CapturaVisual.IsDisposed) {
                    pnlHome();

                    msVisual.Enabled = true;
                    msVisual.Visible = true;
                    msVisual?.Select();
                    //msVisual.Focus();

                    SivevLogger.Information($"No pasa a prueba OBD la placa {Visual_Core.dvar19}: {_RealizarPruebaOBD}, verificación: {Visual_Core.dvar21}");
                }
                return false;
            }
            return _RealizarPruebaOBD;
        }
        #endregion


        #region Prueba OBD
        private async Task<int?> PruebaOBDPanel() {
            MostrarFlujoVisual();
            Visual_Core.dvar29 = _versionTexto;

            LimpiarContenidoFlujo();
            CapturaVisual?.Dispose();
            CapturaVisual = null;

            if (_OBDII == null || _OBDII.IsDisposed)
                _OBDII = new OBDII(Visual_Core);

            var obd = _OBDII;
            obd._Visual = Visual_Core;

            try {
                MostrarContenidoFlujo(obd);

                _vistaFlujoVisual.BeginInvoke(new Action(() => {
                    if (obd.IsDisposed)
                        return;

                    Activate();

                    obd.btnConectar.Visible = true;
                    obd.btnConectar.Enabled = true;

                    if (!obd.btnConectar.Focus())
                        SivevLogger.Warning("Focus() devolvió false en _OBDII.btnConectar",SivevOrigen.Visual);
                }));
                bool ok = await obd.EsperarResultadoAsync();
                SivevLogger.Information($"OBDII: {ok} | ResultadoObdId: {obd.ResultadoObdId}", SivevOrigen.Visual);
                return ok ? obd.ResultadoObdId : null;

            } finally {
                LimpiarContenidoFlujo();

                if (!obd.IsDisposed)
                    obd.Dispose();

                _OBDII = null;
            }
        }
        #endregion

        #region Prueba Humos
        private async Task<bool> RegistrarHumosAsync(LecturaHumosDto lectura, Guid accesoId) {
            if (accesoId == Guid.Empty || lectura.EstacionId == Guid.Empty || lectura.VerificacionId == Guid.Empty)
                throw new InvalidOperationException("Falta identificar el acceso, la estación o la verificación.");

            var opciones = Enum.GetValues<ColorHumo>().ToDictionary(
                color => new TaskDialogButton(color == ColorHumo.Ninguno ? "Sin humo" : $"Humo {color.ToString().ToLowerInvariant()}"),
                color => color);
            var pagina = new TaskDialogPage {
                Caption = "Prueba de humos",
                Heading = "¿Qué observó durante la prueba?",
                Text = "Seleccione una opción para guardar la medición.",
                AllowCancel = true
            };
            foreach (var boton in opciones.Keys)
                pagina.Buttons.Add(boton);
            pagina.Buttons.Add(TaskDialogButton.Cancel);
            pagina.DefaultButton = TaskDialogButton.Cancel;

            while (!IsDisposed && !Disposing) {
                var respuesta = TaskDialog.ShowDialog(this, pagina);
                if (!opciones.TryGetValue(respuesta, out var color)) {
                    if (MessageBox.Show(this, "¿Descartar la medición sin guardarla?", "Prueba de humos",
                        MessageBoxButtons.YesNo, MessageBoxIcon.Warning, MessageBoxDefaultButton.Button2) == DialogResult.Yes)
                        return false;
                    continue;
                }

                lectura.ColorHumo = color;
                lectura.TieneHumo = color != ColorHumo.Ninguno;
                try {
                    var v = Visual_Core;
                    await using var conn = SqlConnectionFactory.Create(server: v.dvar1, db: v.dvar2,
                        user: v.dvar3, pass: v.dvar4, appName: v.dvar5);
                    await conn.OpenAsync();
                    using var scope = new AppRoleScope(conn, role: v.dvar17, password: v.dvar16.ToString().ToUpper());
                    var resultado = await new SivevRepository().SpAppCapturaInspeccionHumosSBDSetAsync(conn, accesoId, lectura);
                    if (resultado.MensajeId != 0 || resultado.ResultadoId < 0 || resultado.Data is null)
                        throw new InvalidOperationException($"MensajeId={resultado.MensajeId}, ResultadoId={resultado.ResultadoId}, Id={resultado.Data}");

                    SivevLogger.Information($"Prueba de humos guardada. LecturaId={resultado.Data}", SivevOrigen.Humos);
                    return true;
                } catch (Exception ex) {
                    SivevLogger.Error($"Error al guardar la prueba de humos: {ex}");
                    if (IsDisposed || Disposing)
                        return false;
                    MessageBox.Show(this, "No se pudo confirmar el guardado. Verifique el registro antes de volver a enviarlo. La medición se conserva.",
                        "Prueba de humos", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                }
            }
            return false;
        }

        private async Task<bool> PruebaHumosPanel(bool? tieneSbd = null) {
            MostrarFlujoVisual();
            Visual_Core.dvar29 = _versionTexto;
            SivevLogger.Information("Iniciando prueba de humos.", SivevOrigen.Visual);
            ucPruebaDeHumos? humos = null;

            try {
                humos = new ucPruebaDeHumos();
                _Humos = humos;

                humos.visual = Visual_Core;

                // Configuramos las instrucciones de la presentación.
                humos.ConfigurarPresentacionHumos(tieneSbd);

                var tareaResultado = humos.EsperarResultadoAsync();

                MostrarContenidoFlujo(humos);
                humos.BringToFront();

                if (!await tareaResultado || humos.ResultadoHumos is not { } lectura)
                    return false;

                return await RegistrarHumosAsync(lectura, Visual_Core.dvar20);

            } catch (Exception ex) {
                SivevLogger.Error($"Error en PruebaHumosPanel: {ex}");
                MostrarMensaje($"Error al iniciar prueba de humos: {ex.Message}");
                return false;

            } finally {
                if (humos != null && !humos.IsDisposed)
                    humos.Dispose();
                _Humos = null;
                pnlHome();
            }
        }
        #endregion

        #region Apagar
        private async void btnApagar_Click(object sender, EventArgs e) {

        }
        private async Task CerrarAplicacionAsync(bool apagarEquipo = false) {
            if (_cerrandoAplicacion) return;
            _cerrandoAplicacion = true;
            try {
                if (!_bitacoraFinalizada) {
                    await FinalizaBiatcoraAplicaciones(Visual_Core);
                    _bitacoraFinalizada = true;
                }
            } catch (Exception ex) {
                SivevLogger.Error($"Error al finalizar bitácora: {ex.Message}");
            }
            if (apagarEquipo)
                Process.Start("shutdown", "/s /t 0");
            else
                Application.Exit();
        }
        #endregion


        #region Utilerias
        private void MostrarMensaje(string mensaje) {
            using (var dlg = new frmMensajes(mensaje)) {
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.TopMost = true;
                dlg.ShowDialog(this);
            }
        }

        private void Frmcredenciales_AccesoObtenido(Guid accesoObtenido) {
            var tcs = _tcsAcceso;
            if (tcs == null || tcs.Task.IsCompleted)
                return;

            bool ok = accesoObtenido != Guid.Empty;
            if (ok)
                Visual_Core.dvar20 = accesoObtenido;

            // El método que espera es dueño de la limpieza del formulario.
            tcs.TrySetResult(ok);
        }

        private string Leer(string nombrePropiedad) {
            string cifrado = _reg.LeerValor(nombrePropiedad, string.Empty);
            if (string.IsNullOrWhiteSpace(cifrado))
                return string.Empty;
            return CryptoHelper.Desencriptar(cifrado);
        }
        private Guid LeerGuid(string nombrePropiedad) {
            string plano = Leer(nombrePropiedad); // usa el método que desencripta
            if (string.IsNullOrWhiteSpace(plano))
                return Guid.Empty;

            return Guid.TryParse(plano, out var g) ? g : Guid.Empty;
        }
        private string LeerString(string nombrePropiedad) {
            string cifrado = _reg.LeerValor(nombrePropiedad, string.Empty);
            if (string.IsNullOrWhiteSpace(cifrado))
                return string.Empty;

            return CryptoHelper.Desencriptar(cifrado);
        }
        private short LeerShort(string nombrePropiedad, short defecto = 0) {
            string plano = LeerString(nombrePropiedad);
            if (string.IsNullOrWhiteSpace(plano))
                return defecto;

            return short.TryParse(plano, out var valor) ? valor : defecto;
        }

        private bool LeerBool(string nombrePropiedad, bool defecto = false) {
            string plano = LeerString(nombrePropiedad);
            if (string.IsNullOrWhiteSpace(plano))
                return defecto;

            return bool.TryParse(plano, out var valor) ? valor : defecto;
        }
        private SpAppBitacoraErroresSet NuevaBitacora(VisualRegistroWindows V, string descripcion, int codigoSql = 0, int codigo = 0, [CallerMemberName] string callerMember = "", [CallerFilePath] string callerFile = "", [CallerLineNumber] int callerLine = 0) {
            return new SpAppBitacoraErroresSet {
                EstacionId = V.dvar15,
                Centro = V.dvar12,
                NombreCpu = Environment.MachineName,
                OpcionMenuId = V.dvar8,
                FechaError = DateTime.Now,
                Libreria = Path.GetFileName(callerFile),
                Clase = Path.GetFileNameWithoutExtension(callerFile),
                Metodo = callerMember,
                CodigoErrorSql = codigoSql,
                CodigoError = codigo,
                DescripcionError = descripcion,
                LineaCodigo = callerLine,
                LastDllError = 0,
                SourceError = "DESCONOCIDO"
            };
        }

        #endregion

        // Conservados por compatibilidad con posibles enlaces del Designer.
        private void TimerHora_Tick(object? sender, EventArgs e) { }
        private void ActualizarVersionYHora() { }

        private async void msApagar_Click(object sender, EventArgs e) {
            var result = MessageBox.Show(
                "¿Desea apagar la aplicación?",
                "Confirmar salida",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question,
                MessageBoxDefaultButton.Button2
            );

            if (result == DialogResult.Yes)
                await CerrarAplicacionAsync(apagarEquipo: true);
        }

        private async void msVisual_Click(object sender, EventArgs e) {
            msVisual.Enabled = false;
            msVisual.Visible = false;
            msApagar.Enabled = false;
            msApagar.Visible = false;

            // Mostrar el contenedor de trabajo mediante BarraLateral.
            MostrarFlujoVisual();

            // Validamos Verificacion
            bool accesoValido = await ValidaCredencial();


            if (!accesoValido) {
                SivevLogger.Information($"Acceso no valido: {accesoValido}");
                MostrarMensaje($"Acceso no valido: {accesoValido} o Acceso Cancelado");
                pnlHome();
                return;
            }
            //Visual_Core.dvar20 = accesoValido;
            SivevLogger.Information($"Se guarda con el accesoId: {Visual_Core.dvar20}");


            bool pruebaVisual = await ListadoVisual();

            if (!pruebaVisual) {
                msApagar.Enabled = true;
                msApagar.Visible = true;
                return;
            }


            await Task.Delay(200);

            int? resultadoObdId = await PruebaOBDPanel();
            SivevLogger.Information($"Resultado OBD: {resultadoObdId} - Placa: {Visual_Core.dvar19}", SivevOrigen.LectorOBD);

            if (resultadoObdId == 3) {
                SivevLogger.Information("Redirigiendo a prueba de humos.", SivevOrigen.Visual);

                await PruebaHumosPanel();
                pnlHome();
            } else {
                pnlHome();
            }
        }

        private void pnlPanelCambios_Paint(object sender, PaintEventArgs e) {

        }

        
        private async void frmBASE_FormClosing(object sender, FormClosingEventArgs e) {
            if (_cerrando)
                return;

            e.Cancel = true;
            _cerrando = true;
            await _cicloVida.FinalizarAsync();
            await FinalizaBiatcoraAplicaciones(Visual_Core);
            Close();
        }
    }
}
