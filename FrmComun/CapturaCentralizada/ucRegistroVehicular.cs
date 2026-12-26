using DocumentFormat.OpenXml.Bibliography;
using DocumentFormat.OpenXml.InkML;
using FontAwesome.Sharp;

//using DPFP_SMA.Utils;
using FrmComun.CapturaCentralizada.Complementos;
using FrmComun.Utils;
using Microsoft.Data.SqlClient;
using SQLSIVEV.Comun.Configuracion;
using SQLSIVEV.Comun.Servicios;
using SQLSIVEV.Domain.Models;
using SQLSIVEV.Infrastructure.Config.Estaciones;
using SQLSIVEV.Infrastructure.Services;
using SQLSIVEV.Infrastructure.Sql;
using SQLSIVEV.Infrastructure.Sql.Vicente;
using SQLSIVEV.Infrastructure.Utils;
using System.Text.RegularExpressions;
using System.Windows.Media;
using static System.Runtime.InteropServices.JavaScript.JSType;

namespace FrmComun.CapturaCentralizada {
    public partial class ucRegistroVehicular : UserControl {
        #region Declaraciones de variables
        private bool _capturaCancelada;
        private readonly SivevConnectionFactory _sql;
        private readonly string _roll;
        private readonly string _passRoll;
        private readonly short _opcionMenu;
        private readonly Guid _estacionId;
        private readonly Guid _accesoId;
        private readonly short _centro;
        private readonly CatalogosCaptura _catalogos;
        private readonly AppRoleSqlExecutor _sqlExecutor;
        private Guid _verificacionId = Guid.Empty;
        private readonly string  _version;
        private Guid _empresaPersonaId;
        private Guid _BiatacoraVisitaId;
        private Guid _verificacionAnteriorId = Guid.Empty;
        private string _rutaDocumentos;
        private readonly VerificentroApiConfig _verificentroApiConfig;
        private string _CentroDomain =string.Empty;
        public event Action? CancelacionSolicitada;
        public event Action? CapturaFinalizada;
        private ConsultaFotocivicasDto? _datosFotocivicas;
        public event Action<bool>? CapturaCancelada;
        public bool Captura { get; private set; } = false;
        private FisicoMecanicaDto? _datosFisicoMecanica;
        private CitasDto? _datosCitas;
        private int _estacionIp;
        private SivevDbSession? _sesionCaptura;
        private bool _documentosRegistrados;

        private short _ucVM_Modelo;
        private int _ucVM_Marca;



        private void UcAccesoConsulta_FotocivicasConsultadas(object? sender, ConsultaFotocivicasDto datos) {
            _datosFotocivicas = datos;
        }

        #endregion
        #region Constructor
        public ucRegistroVehicular(SivevConnectionFactory sql, string roll, string passRoll, short opcionMenu, Guid estacionId, Guid accesoId, short centro, string ruta, VerificentroApiConfig verificentroApiConfig, string centroDomain, string version, int estacionIp) {
            _sql = sql ?? throw new ArgumentNullException(nameof(sql));
            _roll = roll ?? throw new ArgumentNullException(nameof(roll));
            _passRoll = (passRoll ?? throw new ArgumentNullException(nameof(passRoll))).ToUpperInvariant();
            _opcionMenu = opcionMenu;
            _estacionId = estacionId;
            _accesoId = accesoId;
            _centro = centro;
            if (!centroDomain.Equals("AO-91")) {
                _CentroDomain = centroDomain.Replace("-", "");
            } else {
                _CentroDomain = centroDomain;
            }
            _rutaDocumentos = ruta;
            _verificentroApiConfig = verificentroApiConfig;
            _version = version;
            _estacionIp = estacionIp;

            InitializeComponent();

            _sqlExecutor = new AppRoleSqlExecutor(_sql, _roll, _passRoll);

            txtPlaca.TextChanged += (s, ev) => Expresiones.SanitizeByRegex(txtPlaca, @"[^A-HJ-NPR-Z0-9]");
            txtPlaca.MaxLength = 11;
            txtLinea.TextChanged += (s, ev) => Expresiones.SanitizeByRegex(txtLinea, @"[^1-7]");
            txtPlaca.Focus();
            //FlujoGrama(EtapaCaptura.Inicio);
            _catalogos = new CatalogosCaptura(sql: _sql, roll: _roll, passRoll: _passRoll, estacion: _estacionId, accesoId: _accesoId, opcionMenu: _opcionMenu, centro: _centro);

            ucVisitante1.Acceso += ucVisitante1_Acceso;

            gbVinModelo.Visible = false;
            gbAcceso.Visible = false;
            gbVisitante.Visible = false;

            tcPrincipal.TabPages.Remove(tpTC);
            tcPrincipal.TabPages.Remove(tpDocumentosAdicionales);


            Load += ucRegistroVehicular_Load;
            ucVinModelo1.ConsultarVin += ucVinModelo1_ConsultarVin;
            ucSeleccionVehiculo1.Seleccionar += ucSeleccionVehiculo1_Seleccionar;

            ucTarjetaCirculacion1.Editar += btnEditarTarjetaCirculacion_Click;
            ucTarjetaCirculacion1.Guardar += btnGuardarTarjetaCirculacion_Click;
            ucEscaneoDocumentos1.GuardarClick += ucEscaneoDocumentos1_GuardarClick;
            ucEscaneoDocumentos1.AntesDeEscanearAsync += RegistrarDocumentosAdicionalesAsync;


            ucAccesoConsulta1.Configurar(_verificentroApiConfig, _CentroDomain);
            ucAccesoConsulta1.CapturaCancelada += ucAccesoConsulta1_CapturaCancelada;
            ucAccesoConsulta1.CrearVerificacion += ucAccesoConsulta1_CrearVerificacion;
            ucAccesoConsulta1.FotocivicasConsultadas += UcAccesoConsulta_FotocivicasConsultadas;
            ucAccesoConsulta1.FisicoMecanicaConsultada += datosFM => {
                RecibirFisicoMecanica(datosFM);
            };
            ucAccesoConsulta1.CitasConsultada += datosCitas => {
                RecibirCitas(datosCitas);
            };


            ucEscaneoDocumentos1.ReiniciarValidacionDocumentos();

        }
        private void RecibirFisicoMecanica(FisicoMecanicaDto datosFM) {
            _datosFisicoMecanica = datosFM;
        }
        private void RecibirCitas(CitasDto datosCitas) {
            _datosCitas = datosCitas;
        }
        #endregion

        #region Load y eventos de captura
        private async void ucRegistroVehicular_Load(object? sender, EventArgs e) {
            try {
                await _catalogos.CargarAsync();
                ucTarjetaCirculacion1.CargarMarcas(_catalogos.Marcas);
                ucTarjetaCirculacion1.CargarCombustibles(_catalogos.Combustibles);
                ucTarjetaCirculacion1.FiltroSubmarcaChanged += Tarjeta_FiltroSubmarcaChanged;
                ucTarjetaCirculacion1.SubmarcaSeleccionada += ucTarjetaCirculacion1_SubmarcaSeleccionada;
                ucAccesoConsulta1.CargarMotivosAcceso(_catalogos.MotivosAcceso);

                ///*
                BeginInvoke(() => {
                    txtPlaca.Focus();
                    txtPlaca.SelectAll();
                });
                //*/
            } catch (Exception ex) {
                Mostrar.Mensaje("Error al cargar catálogos", ex.ToString());
                SivevLogger.Warning($"No fue posible cargar los catálogos: {ex}", SivevOrigen.Captura);
            }
        }
        #endregion


        private void txtPlaca_KeyDown(object sender, KeyEventArgs e) {
            if (e.KeyCode == Keys.Enter) {
                e.SuppressKeyPress = true;
                txtPlaca.Enabled = false;
                IniciarCaptura();
            }
        }
        private void ucTarjetaCirculacion1_SubmarcaSeleccionada(object? sender, EventArgs e) {
            int? submarcaId = ucTarjetaCirculacion1.SubmarcaId;

            if (submarcaId is null)
                return;
        }


        #region INICIAR CAPTURA, REVISAMOS SI LA PLACA TIENE EL FORMATO Y ESTE EN PERIODO
        private void IniciarCaptura() {
            if (string.IsNullOrWhiteSpace(txtPlaca.Text)) {
                Mostrar.Mensaje("Error", "Debe ingresar una placa válida.");
                txtPlaca.Clear();
                txtPlaca.Focus();
                txtPlaca.Text = string.Empty;
                return;
            }
            gbVisitante.Visible = true;
            ucVisitante1.EnfocarNombre();
        }
        #endregion

        #region METER AQUI EL STORE PARA GUARDAR EL VISITANTE Y OBTENER EL ID DE ACCESO
        private async void ucVisitante1_Acceso(object? sender, EventArgs e) {
            string nombre = ucVisitante1.Nombre;
            string apellidoP = ucVisitante1.ApellidoPaterno;
            string apellidoM = ucVisitante1.ApellidoMaterno;

            if (string.IsNullOrWhiteSpace(nombre) || string.IsNullOrWhiteSpace(apellidoP) || string.IsNullOrWhiteSpace(apellidoM)) {
                Mostrar.Mensaje("Error", "Debe ingresar el nombre completo del visitante.");
                ucVisitante1.EnfocarNombre();
                return;

            }
            ucVisitante1.RegistoActivado();
            // CONFIGURACION DE AUDEUDOS
            gbAcceso.Visible = true;

            ucAccesoConsulta1.Placa = txtPlaca.Text.Trim();
            ucAccesoConsulta1._bitacoraVisitaId = _BiatacoraVisitaId;
            ucAccesoConsulta1._estacionId = _estacionId;
            ucAccesoConsulta1._accesoId = _accesoId;
            ucAccesoConsulta1._sqlExecutor = _sqlExecutor;
            ucAccesoConsulta1.HabilitarCrearVerificacion();
            ucAccesoConsulta1.MotivosAccesoDefecto();
            ucAccesoConsulta1.HabilitarBotonBusqueda();
            try {
                Cursor = Cursors.WaitCursor;
                await ucAccesoConsulta1.ConsultarCitasYAdeudos();
            } finally {
                Cursor = Cursors.Default;
            }
            
            ucAccesoConsulta1.HabilitarCrearVerificacion(true);
            ucAccesoConsulta1.EnfocarMotivoAcceso();

        }
        #endregion





        #region Tarjeta de Circulacion cambio de submarca
        private async void Tarjeta_FiltroSubmarcaChanged(object? sender, EventArgs e) {
            int? marcaId = ucTarjetaCirculacion1.MarcaId;
            int modelo = ucTarjetaCirculacion1.Modelo;

            if (marcaId is null) {
                Mostrar.Mensaje("Adevertencia", "Debe ingresar un marca válida.");
                return;
            }
            if (modelo <= 0) {
                Mostrar.Mensaje("Adevertencia", "Debe ingresar un modelo válido.");
                return;
            }
            ucTarjetaCirculacion1.bloqueoMarcaModelo();
            //*
            await _catalogos.CargarSubmarcasAsync(_ucVM_Marca, _ucVM_Modelo);
            ucTarjetaCirculacion1.CargarSubmarcas(_catalogos.Submarcas);

            //*/
        }
        #endregion
        
        
        
        
        /*
            REVISAR PARA CREAR LA VERIFICACION, 
            YA QUE AHORA SE CREA DESDE EL MODULO DE ACCESO, 
            Y NO DESDE EL FORMULARIO DE CAPTURA
         */
        #region Crear verificacion 
        private async void ucAccesoConsulta1_CrearVerificacion(object? sender, CrearVerificacionEventArgs e) {
            var datos = e.Datos;
            ucAccesoConsulta1.RegistoActivado();
            _datosFotocivicas.MensajeTenencia = WebServicesHelp.DecodificarUnicode(
                _datosFotocivicas.MensajeTenencia
                ?? "No hubo conexión con el servidor de Finanzas."
            );

            string nombre = ucVisitante1.Nombre;
            string apellidoP = ucVisitante1.ApellidoPaterno;
            string apellidoM = ucVisitante1.ApellidoMaterno;
            
            try {
                Cursor = Cursors.WaitCursor;
                _sesionCaptura = await _sql.OpenSessionAsync(
                       new AppRoleConfig {
                           Nombre = _roll,
                           Password = _passRoll,
                           Habilitado = true
                       }
                   );

                var repo = new SivevRepository();
                var connApp = _sesionCaptura.Connection;

                var r = await repo.SpAppCapturaIniciaWebSrv2026Async(
                        cnn: connApp,
                        estacionId: _estacionId,
                        accesoId: _accesoId,
                        placa: txtPlaca.Text.Trim(),
                        pet: ucAccesoConsulta1.PET,
                        respuesta: _datosFotocivicas,
                        HaceFisicoMecanica: ucAccesoConsulta1.byMotivoAccesoId,
                        SrvWebFisicoMecanica: _datosFisicoMecanica?.documentalAprobada ?? false
                    );

                // 50646.- No hay conexion al web service de finanzas
                if (r.MensajeId != 0 && r.MensajeId != 50789 && r.MensajeId != 50646) {
                    var error = await repo.MensajeIdSQL(connApp, $"Error en SpAppCapturaIniciaWebSrv2026 {r.MensajeId}", r.MensajeId);
                    Mostrar.Mensaje("Advertencia al iniciar verificación", error.Mensaje);
                    //50777.-	No se puede iniciar una nueva captura mientras exista un proceso de verificación activo con la misma placa
                    //53325.-   NO CUMPLE CON LA DOCUMENTAL PARA PRUEBA FÍSICO MÉCANICA
                    if (r.MensajeId == 50690) {
                        SivevLogger.Warning("No hay comunicacion a la SMA, El enlace VPN no esta activo (50690)", SivevOrigen.WebServicesCaptura);
                    }
                    if (r.MensajeId == 50777 || r.MensajeId == 53325 || r.MensajeId == 50690) {
                        ucAccesoConsulta1_CapturaCancelada(true);
                    }
                    return;
                }
                //50789.-   La placa presenta adeudos de tenencias o de infracciones de tránsito al GDF.
                //La prueba no puede continuar.
                //Avance el vehículo al área de entrega de resultados
                if (r.MensajeId != 0 && r.MensajeId == 50789) {
                    string detalleAdeudos = ConstruirMensajeAdeudos(_datosFotocivicas);

                    Mostrar.Mensaje("Acceso rechazado", detalleAdeudos);
                    SivevLogger.Error("Acceso rechazado por adeudos pendientes.", SivevOrigen.WebServicesCaptura);
                    ucAccesoConsulta1_CapturaCancelada(true);
                    return;
                }
                if (r.MensajeId == 50646) {
                    SivevLogger.Warning("Se permite continuar la captura por falta de conexión con Finanzas (50646).", SivevOrigen.WebServicesCaptura);
                }
                if (r.VerificacionId is null) {
                    Mostrar.Mensaje("Error", "No se recibió un identificador de verificación.");
                    ucAccesoConsulta1_CapturaCancelada(true);
                    return;
                }
                _verificacionId = r.VerificacionId.Value;

                var rBitacora = await repo.SpAppCapturaBitacoraVisitasSet(
                        cnn: connApp,
                        estacionId: _estacionId,
                        accesoId: _accesoId,
                        Nombre: nombre,
                        Paterno: apellidoP,
                        Materno: apellidoM,
                        MotivoAccesoId: ucAccesoConsulta1.byMotivoAccesoId ?? (byte)0,
                        VerificacionId: _verificacionId
                    );


                if (rBitacora.MensajeId != 0) {
                    var errorBitacora = await repo.MensajeIdSQL(connApp, $"Error en SpAppCapturaBitacoraVisitasSet {rBitacora.MensajeId}", rBitacora.MensajeId);
                    Mostrar.Mensaje("Error al registrar al ciudadano", $"MensajeId: {errorBitacora.MensajeId}, Mensaje: {errorBitacora.Mensaje}");
                    CancelacionSolicitada?.Invoke();
                    return;
                }
                if (rBitacora.Data is BitacoraVisitasDto bitacoraVisita && bitacoraVisita.BitacoraVisitaId != Guid.Empty) {
                    _empresaPersonaId = bitacoraVisita.EmpresaPersonaId;
                }
                if (rBitacora.Data is BitacoraVisitasDto bitacoraVisita2 && bitacoraVisita2.EmpresaPersonaId != Guid.Empty) {
                    _BiatacoraVisitaId = bitacoraVisita2.BitacoraVisitaId;
                }

                // Guardar citas en bitácora de Citas
                var rcitas = await repo.SpAppBitacoraCitasSWSet(cnn: connApp, estacionId: _estacionId, VerificacionId: _verificacionId,accesoId: _accesoId, bitacoraVisitaId: _BiatacoraVisitaId, citas:_datosCitas);
                if (rcitas.MensajeId != 0) {
                    var error = await repo.MensajeIdSQL(connApp, $"Error en SpAppBitacoraCitasSWSet {rcitas.MensajeId}", rcitas.MensajeId);
                    Mostrar.Mensaje("Error al consultar el servicio de citas", error.Mensaje);
                    return;
                }
                if (ucAccesoConsulta1.byMotivoAccesoId == 8 && _datosFisicoMecanica.documentalAprobada == false) {
                    var rFM = await repo.SpAppCapturaConsultaSemovi2026Set(
                                cnn: connApp,
                                estacionId: _estacionId,
                                accesoId: _accesoId,
                                verificacionId: Guid.Empty,
                                placa: txtPlaca.Text,
                                vin: "DESCONOCIDO",
                                modelo: 1900,
                                tipoServicio: _datosFisicoMecanica.origen,
                                fechaTC: new DateTime(1900, 1, 1),
                                testFM: _datosFisicoMecanica.documentalAprobada ?? false,
                                ConexionWs: false,
                                MensajeFM: _datosFisicoMecanica.mensaje,
                                Status: _datosFisicoMecanica.status is null or 0 ? null : (short?)_datosFisicoMecanica.status
                            );
                    ucAccesoConsulta1_CapturaCancelada(true);
                }

                ucAccesoConsulta1.HabilitarCrearVerificacion(false);
                gbVinModelo.Visible = true;
                ucVinModelo1.EnfocarVin();
            } catch (Exception ex) {
                Mostrar.Mensaje("Error al iniciar verificación", ex.Message);
                SivevLogger.Error($"SpAppCapturaIniciaWebSrvNew: {ex}", SivevOrigen.Captura);
            } finally {
                Cursor = Cursors.Default;
            }

            switch (_datosCitas.codigoRespuesta) {
                // CASOS QUE NO PUEDEN CONTINUAR
                case "V03":
                case "V05":
                    Mostrar.Mensaje("Acceso rechazado", $"Centro: {_datosCitas.centro}\nFecha: {_datosCitas.fechaCita} {_datosCitas.horaCita}\n\n{_datosCitas.mensaje}");
                    ucAccesoConsulta1_CapturaCancelada(true);
                    return;


                // CASOS QUE SÍ PUEDEN CONTINUAR
                case "V06":
                case "S01":
                    break;


                // RESPUESTA NO CONTEMPLADA
                default:
                    SivevLogger.Warning($"Respuesta de citas no reconocida:\n{_datosCitas.codigoRespuesta}\n\n{_datosCitas.mensaje}", SivevOrigen.Captura);
                    //Mostrar.Mensaje("Advertencia", $"Respuesta de citas no reconocida:\n{_datosCitas.codigoRespuesta}\n\n{_datosCitas.mensaje}");
                    return;
            }




        }
        private static string ConstruirMensajeAdeudos(ConsultaFotocivicasDto datos) {
            var mensajes = new List<string>();

            switch (datos?.AdeudoTenencia) {
                case true:
                    string tenencias = string.Join(", ", datos?.Tenencias ?? []);
                    string mensaje = WebServicesHelp.DecodificarUnicode(datos?.MensajeTenencia ?? string.Empty).Replace("|", Environment.NewLine);

                    mensajes.Add(
                        $"ADEUDO DE TENENCIA\n" +
                        $"Ejercicio(s): {(string.IsNullOrWhiteSpace(tenencias) ? "No especificados" : tenencias)}\n" +
                        $"{mensaje}"
                    );
                    break;

                case null:
                    mensajes.Add(
                        "ADEUDO DE TENENCIA\n" +
                        "No fue posible obtener información del servicio web."
                    );
                    break;
            }
            switch (datos?.AdeudoSancion) {
                case true:
                    int sancionesPendientes = datos?.Sanciones?.Count ?? 0;
                    mensajes.Add($"SANCIONES AMBIENTALES\nRegistros reportados: {sancionesPendientes}");
                    break;

                case null:
                    mensajes.Add("SANCIONES AMBIENTALES\nNo fue posible obtener información del servicio web.");
                    break;
            }
            int economicasPendientes = datos.Economicas?.Count(x => string.Equals(x.Status, "NO PAGADA",StringComparison.OrdinalIgnoreCase)) ?? 0;
            switch (datos?.AdeudoInfraccion, economicasPendientes) {
                case (true, _) or (_, > 0):
                    mensajes.Add($"INFRACCIONES ECONÓMICAS\nPendientes: {economicasPendientes}");
                    break;

                case (null, _):
                    mensajes.Add("INFRACCIONES ECONÓMICAS\nNo fue posible obtener información del servicio web.");
                    break;
            }

            if (datos.Fotocivicas?.TieneAdeudo == true) {
                var foto = datos.Fotocivicas;
                mensajes.Add(
                    $"FOTOCÍVICAS\n" +
                    $"Puntos: {foto.Puntos}\n" +
                    $"Curso en línea: {(foto?.DebeEnLinea switch { true => "Sí", false => "No", null => "Sin conexión a servicio web" })}\n" +
                    $"Curso presencial: {(foto?.DebePresencial switch { true => "Sí", false => "No", null => "Sin conexión a servicio web" })}\n" +
                    $"Amonestaciones: {(foto?.DebeAmonestaciones switch { true => "Sí", false => "No", null => "Sin conexión a servicio web" })}"
                );
            }
            return mensajes.Count > 0 ? string.Join($"{Environment.NewLine}{Environment.NewLine}",mensajes) : "Finanzas reportó una condición de adeudo, pero no proporcionó detalles adicionales.";
        }
        #endregion

        #region Buscar Documentos Adicionales  
        private async void BuscarDocumentos() {
            try {

                var repo = new SivevRepository();
                var connApp = _sesionCaptura?.Connection ?? throw new InvalidOperationException("No existe una sesión SQL activa.");
                var r = repo.SpAppCapturaDocumentosAdicionalesGet(
                        cnn: connApp,
                        estacionId: _estacionId,
                        accesoId: _accesoId,
                       verificacionId:_verificacionId
                    );

                if (r.MensajeId != 0) {
                    var error = await repo.MensajeIdSQL(connApp, $"Error en SpAppCapturaDocumentosAdicionalesGet {r.MensajeId}", r.MensajeId);
                    Mostrar.Mensaje("Error", $"Al obtener el listado de documentos adicionales\n{error.Mensaje}");
                    return;
                }
                foreach (var documento in r.Data) {
                    if (documento.TipoDocumentoId == 14) {
                        documento.Fecha = ucTarjetaCirculacion1.FechaTC;
                        documento.ValorReferencia = ucTarjetaCirculacion1.FolioTarjetaCirculacion;
                    } else {
                        documento.Fecha = new DateTime(1900, 1, 1);
                        documento.ValorReferencia = string.Empty;
                    }
                }

                ucDocumentosAdicionales1.CargarDocumentos(r.Data);
                ucEscaneoDocumentos1.BloqueoPorDocumentosAdicionales();
            } catch (Exception ex) {
                Mostrar.Mensaje("Error obtener el listado de documentos adicionales", ex.Message);
                SivevLogger.Error($"SpAppCapturaDocumentosAdicionalesGet: {ex}", SivevOrigen.Captura);
            }
        }
        #endregion

        #region VIN Modelo
        private async void ucVinModelo1_ConsultarVin(object? sender, EventArgs e) {
            try {
                if (_verificacionId == Guid.Empty) {
                    Mostrar.Mensaje("Error", "Primero debe iniciar la verificación.");
                    return;
                }
                string vin = ucVinModelo1.Vin ?? string.Empty;

                if (vin.Length == 17 && !ValidarVIN(vin, out _)) {
                    bool continuar = Mostrar.Pregunta(
                        titulo: "Advertencia de captura de VIN",
                        pregunta: $"El VIN capturado: {vin} no supera la validación del dígito verificador.\n\n" +
                                  "Es posible que exista un error de captura. Compruebe que los caracteres coincidan con el VIN del vehículo.\n\n" +
                                  "¿Desea continuar con la captura o editar el VIN?",
                        textoAceptar: "Continuar captura",
                        textoNegativo: "Editar VIN"
                    );

                    if (!continuar) {
                        ucVinModelo1.EditarVinInvalido();
                        return;
                    }
                }



                ucVinModelo1.HabilitarModulo(false);
                var repo = new SivevRepository();
                var connApp = _sesionCaptura?.Connection ?? throw new InvalidOperationException("No existe una sesión SQL activa.");

                var r = await repo.SpAppCapturaVinModeloSetAsync(
                        cnn: connApp,
                        estacionId: _estacionId,
                        accesoId: _accesoId,
                        verificacionId: _verificacionId,
                        vin: ucVinModelo1.Vin,
                        odometro: 0
                    );
                
                if (r.MensajeId != 0) {
                    var error = await repo.MensajeIdSQL(connApp,  $"CapturaVinModeloSet {r.MensajeId}", r.MensajeId);
                    if (r.MensajeId == 50367) {
                        Mostrar.Mensaje("Advertencia", $"Mensaje {r.MensajeId}: {error.Mensaje}\nMande ticket de soporte para la estructura del VIN:{ucVinModelo1.Vin} 💀");
                        SivevLogger.Warning ($"Advertencia al capturar VIN, {error.Mensaje}", SivevOrigen.Captura);
                        ucAccesoConsulta1_CapturaCancelada();
                        return;
                    }
                    Mostrar.Mensaje($"Advertencia {r.MensajeId}: captura NIV", error.Mensaje);
                    SivevLogger.Warning($"Advertencia al capturar VIN, {error.Mensaje}", SivevOrigen.Captura);
                    return;
                }
                if (r.Modelo <= 0) {
                    Mostrar.Mensaje("VIN", "No se obtuvo un modelo válido.");
                    return;
                }
                
                _ucVM_Modelo = r.Modelo;
                _ucVM_Marca = r.MarcaId;
                
                ucTarjetaCirculacion1.EstablecerModelo(_ucVM_Modelo);
                ucTarjetaCirculacion1.SeleccionarMarca(_ucVM_Marca);
                await _catalogos.CargarSubmarcasAsync(_ucVM_Marca, _ucVM_Modelo);

                ucSeleccionVehiculo_ConsultarVin();
                MostrarTabTC();

            } catch (Exception ex) {
                Mostrar.Mensaje("Error al capturar VIN", ex.Message);
                SivevLogger.Error($"SpAppCapturaVinModeloSet: {ex}", SivevOrigen.Captura);
            }
        }
        private void MostrarTabTC() {
            if (!tcPrincipal.TabPages.Contains(tpTC)) {
                tcPrincipal.TabPages.Add(tpTC);
            }
            tcPrincipal.SelectedTab = tpTC;
        }
        #endregion

        #region Verificacion anterior
        private async void ucSeleccionVehiculo_ConsultarVin() {
            try {
                if (_verificacionId == Guid.Empty) {
                    Mostrar.Mensaje("Error", "Primero debe iniciar la verificación.");
                    return;
                }
                var repo = new SivevRepository();
                var connApp = _sesionCaptura?.Connection ?? throw new InvalidOperationException("No existe una sesión SQL activa.");
                var r = await repo.SpAppCapturaVerificacionesAnterioresGetAsync(cnn: connApp, estacionId: _estacionId, accesoId: _accesoId, verificacionId: _verificacionId);

                if (r.MensajeId != 0) {
                    var error = await repo.MensajeIdSQL(connApp,  $"Error al consultar verificaciones anteriores {r.MensajeId}", r.MensajeId);
                    Mostrar.Mensaje("Error al consultar verificaciones anteriores", error.Mensaje);
                    return;
                }

                /*
                 ======================================================================================================================
                    MODIFICACION PARA NO MOSTRAR EL MODULO DE SELECCION DE VEHICULO, YA QUE AHORA SE CREA DESDE EL MODULO DE ACCESO,
                 ======================================================================================================================
                 */

                if (r.Data is { Count: 1 }) {
                    var vehiculo = r.Data.First();

                    if (vehiculo.MarcaId == 0 &&
                        vehiculo.SubMarcaId == 0 &&
                        vehiculo.CombustibleId == 0 &&
                        vehiculo.Marca == "DESCONOCIDO" &&
                        vehiculo.SubMarca == "DESCONOCIDO" &&
                        vehiculo.Combustible == "DESCONOCIDO" &&
                        vehiculo.Nombre == "DESCONOCIDO" &&
                        vehiculo.ApelPaterno == "DESCONOCIDO" &&
                        vehiculo.ApelMaterno == "DESCONOCIDO" &&
                        vehiculo.TarjetaFolio == "DESCONOCIDO" &&
                        vehiculo.TarjetaFecha == new DateTime(1900, 1, 1) &&
                        vehiculo.CertificadoFolio == 0) {

                        gbSeleccionVehicular.Visible = false;
                        gbSeleccionVehicular.Enabled = false;

                        tlpFila2.RowStyles[0].SizeType = SizeType.Percent;
                        tlpFila2.RowStyles[0].Height = 0;

                        tlpFila2.RowStyles[1].SizeType = SizeType.Percent;
                        tlpFila2.RowStyles[1].Height = 100;


                        ucTarjetaCirculacion1.EnfocarNombre();
                        ucTarjetaCirculacion1.EstablecerModoEdicion(true);

                        ucTarjetaCirculacion1.EstablecerModelo (_ucVM_Modelo);
                        ucTarjetaCirculacion1.SeleccionarMarca(_ucVM_Marca);
                        await _catalogos.CargarSubmarcasAsync(_ucVM_Marca, _ucVM_Modelo);
                        
                        ucTarjetaCirculacion1.CargarSubmarcas(_catalogos.Submarcas);
                        //ucTarjetaCirculacion1.bloqueoMarcaModelo();

                        return;
                    }
                }

                ucSeleccionVehiculo1.CargarVehiculos(r.Data);





            } catch (Exception ex) {
                Mostrar.Mensaje("Error al consultar la verificación anterior", ex.Message);
                SivevLogger.Error($"SpAppCapturaVerificacionesAnterioresGetAsync: {ex}", SivevOrigen.Captura);
            }
        }


        #region Seleccionar vehiculo
        private async void ucSeleccionVehiculo1_Seleccionar(object? sender, EventArgs e) {
            var vehiculo = ucSeleccionVehiculo1.VehiculoSeleccionado;

            if (vehiculo is null)
                return;

            _verificacionAnteriorId = vehiculo.VerificacionAntId;

            string vin = vehiculo.Vin;
            int marcaId = vehiculo.MarcaId;
            int submarcaId =  vehiculo.SubMarcaId;
            int modelo = vehiculo.Modelo;
            byte combustibleId = vehiculo.CombustibleId;


            ucTarjetaCirculacion1.EstablecerModelo(modelo);
            ucTarjetaCirculacion1.SeleccionarMarca(marcaId);
            ucTarjetaCirculacion1.bloqueoMarcaModelo();

            await _catalogos.CargarSubmarcasAsync(marcaId, modelo);
            ucTarjetaCirculacion1.CargarSubmarcas(_catalogos.Submarcas);

           ucTarjetaCirculacion1.SeleccionarSubMarca(submarcaId);






            if (vehiculo.ApelPaterno.Equals("DESCONOCIDO") && vehiculo.ApelMaterno.Equals("DESCONOCIDO")) {
                ucTarjetaCirculacion1.EstablecerPersonaMoral(vehiculo.Nombre);
            } else {
                ucTarjetaCirculacion1.EstablecerPersonaFisica(vehiculo.Nombre, vehiculo.ApelPaterno, vehiculo.ApelMaterno);
            }
            
            ucTarjetaCirculacion1.CargarTarjetaForlio(vehiculo.TarjetaFolio);
            ucTarjetaCirculacion1.CargarFechaTC(vehiculo.TarjetaFecha.Value);
            if (combustibleId == 0 && string.Equals(vehiculo.TarjetaFolio?.Trim(), "DESCONOCIDO", StringComparison.OrdinalIgnoreCase)) {
                combustibleId = 1;
            }
            ucTarjetaCirculacion1.LimitarCombustiblesTubosDeEscape(ucAccesoConsulta1.byMotivoAccesoId, combustibleId);
            //Mostrar.Mensaje("Verificación anterior", $"Se cargaron los datos de la verificación anterior.\n\nMarca: {vehiculo.Marca}\nSubmarca: {vehiculo.SubMarca}\nModelo: {vehiculo.Modelo}\nCombustible: {vehiculo.Combustible}\nNombre: {vehiculo.Nombre} {vehiculo.ApelPaterno} {vehiculo.ApelMaterno}\nFolio TC: {vehiculo.TarjetaFolio}\nFecha TC: {vehiculo.TarjetaFecha?.ToString("dd/MM/yyyy") ?? "DESCONOCIDO"}");
            //ucTarjetaCirculacion1.SeleccionarCombustible(combustibleId);
        }
        #endregion
        #region Editar Tarjeta de Circulacion 
        private async void btnEditarTarjetaCirculacion_Click(object? sender, EventArgs e) {
            ucTarjetaCirculacion1.EstablecerModoEdicion(true);
            ucTarjetaCirculacion1.EnfocarNombre();
            /*
            ucTarjetaCirculacion1.EstablecerModelo(_ucVM_Modelo);
            ucTarjetaCirculacion1.SeleccionarMarca(_ucVM_Marca);

            await _catalogos.CargarSubmarcasAsync(_ucVM_Marca, _ucVM_Modelo);
            ucTarjetaCirculacion1.CargarSubmarcas(_catalogos.Submarcas);
            ucTarjetaCirculacion1.bloqueoMarcaModelo();
            */

            ucTarjetaCirculacion1.LimitarCombustiblesTubosDeEscape(ucAccesoConsulta1.byMotivoAccesoId);
        }
        #endregion
        #region Guardar Tarjeta de Circulacion 
        private async void btnGuardarTarjetaCirculacion_Click(object? sender, EventArgs e) {
            try {
                if (_verificacionId == Guid.Empty) {
                    Mostrar.Mensaje("Error", "Primero debe iniciar la verificación.");
                    SivevLogger.Error("Se saltaron la creación de verificación.", SivevOrigen.Captura);
                    ucAccesoConsulta1_CapturaCancelada(true);
                    return;
                }
                if (ucTarjetaCirculacion1.SubmarcaId is null) {
                    Mostrar.Mensaje("Advertencia", "Debe seleccionar una submarca.");
                    SivevLogger.Warning("No se encontro vericacón anterior", SivevOrigen.Captura);
                    btnEditarTarjetaCirculacion_Click(sender, e);
                    return;
                }
                if (ucTarjetaCirculacion1.CombustibleId is null) {
                    Mostrar.Mensaje("Advertencia", "Debe seleccionar un combustible.");
                    SivevLogger.Warning("No seleccionaron el combustible.", SivevOrigen.Captura);
                    btnEditarTarjetaCirculacion_Click(sender, e);
                    ucTarjetaCirculacion1.EnfocarCombustible();
                    return;

                }
                if (ucTarjetaCirculacion1.ClaveVehicular is null) {
                    Mostrar.Mensaje("Advertencia", "Debe capturar la clave vehicular");
                    SivevLogger.Warning("No registraron la clave vehicular", SivevOrigen.Captura);
                    btnEditarTarjetaCirculacion_Click(sender, e);
                    ucTarjetaCirculacion1.EnfocarClaveVehicular();  
                    return;
                }
                if (ucTarjetaCirculacion1.Nombre is null || ucTarjetaCirculacion1.Nombre.Equals("DESCONOCIDO")) {
                    Mostrar.Mensaje("Advertencia", "Debe capturar el nombre");
                    SivevLogger.Warning("No registraron el nombre", SivevOrigen.Captura);
                    btnEditarTarjetaCirculacion_Click(sender, e);
                    ucTarjetaCirculacion1.EnfocarNombre();
                    return;
                }
                if ((ucTarjetaCirculacion1.ApellidoPaterno is null || ucTarjetaCirculacion1.ApellidoPaterno.Equals("DESCONOCIDO")) && ucTarjetaCirculacion1.EsPersonaFisica) {
                    Mostrar.Mensaje("Advertencia", "Debe capturar el apellido paterno");
                    SivevLogger.Warning("No registraron el apellido paterno", SivevOrigen.Captura);
                    btnEditarTarjetaCirculacion_Click(sender, e);
                    ucTarjetaCirculacion1.EnfocarApellidoPaterno();
                    return;
                }

                if ((ucTarjetaCirculacion1.ApellidoMaterno is null || ucTarjetaCirculacion1.ApellidoMaterno.Equals("DESCONOCIDO")) && ucTarjetaCirculacion1.EsPersonaFisica) {
                    Mostrar.Mensaje("Advertencia", "Debe capturar el apellido materno");
                    SivevLogger.Warning("No registraron el apellido materno", SivevOrigen.Captura);
                    btnEditarTarjetaCirculacion_Click(sender, e);
                    ucTarjetaCirculacion1.EnfocarApellidoMaterno();
                    return;
                }
                if (ucTarjetaCirculacion1.FechaTC.Date == new DateTime(1900, 1, 1)) {
                    Mostrar.Mensaje("Advertencia", "Debe capturar la fecha de la tarjeta de circulación");
                    SivevLogger.Warning("No registraron la fecha de la tarjeta de circulación", SivevOrigen.Captura);
                    btnEditarTarjetaCirculacion_Click(sender, e);
                    ucTarjetaCirculacion1.EnfocarFechaTC();
                    return;
                }
                if (ucTarjetaCirculacion1.FolioTarjetaCirculacion is null || ucTarjetaCirculacion1.FolioTarjetaCirculacion.Equals("DESCONOCIDO") || ucTarjetaCirculacion1.FolioTarjetaCirculacion.Equals("")) {
                    Mostrar.Mensaje("Advertencia", "Debe capturar el folio de la tarjeta de circulación");
                    SivevLogger.Warning("No registraron el folio de la tarjeta de circulación", SivevOrigen.Captura);
                    btnEditarTarjetaCirculacion_Click(sender, e);
                    ucTarjetaCirculacion1.EnfocarFolioTC();
                    return;
                }

                bool esEmpresa = !ucTarjetaCirculacion1.EsPersonaFisica;
                string apellidoPaterno = esEmpresa ? "DESCONOCIDO" : ucTarjetaCirculacion1.ApellidoPaterno;
                string apellidoMaterno = esEmpresa ? "DESCONOCIDO" : ucTarjetaCirculacion1.ApellidoMaterno;

                // Bloquear mientras se ejecuta el store
                ucTarjetaCirculacion1.EsperarStore();

                var repo = new SivevRepository();
                var connApp = _sesionCaptura?.Connection ?? throw new InvalidOperationException("No existe una sesión SQL activa.");

               

                var r = await repo.SpAppCapturaDatosSet2026Async(
                        cnn: connApp,
                        estacionId: _estacionId,
                        accesoId: _accesoId,
                        verificacionId: _verificacionId,
                        verificacionAntId: _verificacionAnteriorId,

                        submarcaId:  ucTarjetaCirculacion1.SubmarcaId.Value,
                        combustibleId: ucTarjetaCirculacion1.CombustibleId.Value,
                        esEmpresa: esEmpresa,
                        nombre: ucTarjetaCirculacion1.Nombre,
                        apelPaterno: apellidoPaterno,

                        apelMaterno: apellidoMaterno,
                        tarjetaFolio: ucTarjetaCirculacion1.FolioTarjetaCirculacion,
                        tarjetaFecha: ucTarjetaCirculacion1.FechaTC,
                        tubosEscape:  ucTarjetaCirculacion1.TubosEscape,
                        imagenFactura: new byte[] { 0x00, 0x00, 0x00 },
                        imagenTarjetaCirculacion: new byte[] { 0x00, 0x00, 0x00 },
                        ClaveVehicular: ucTarjetaCirculacion1.ClaveVehicular ?? 0,
                        TarjetaCirculacionElectronica: ucTarjetaCirculacion1.TarjetaCirculacionElectronica
                    );

                if (r.MensajeId != 0) {
                    var error = await repo.MensajeIdSQL(connApp,  $"Error en SpAppCapturaDatosSet {r.MensajeId}", r.MensajeId);
                    if (r.MensajeId == 50135) {
                        Mostrar.Mensaje("Advertencia al guardar tarjeta de circulación", error.Mensaje);
                        SivevLogger.Warning($"Advertencia al guardar tarjeta de circulación\n{error.Mensaje}", SivevOrigen.Captura);
                        ucTarjetaCirculacion1.EstablecerModoEdicion(true);
                        ucTarjetaCirculacion1.EsperarStore(true);
                        return;
                    }
                    Mostrar.Mensaje("Error al guardar tarjeta de circulación", error.Mensaje);
                    SivevLogger.Error($"Error al guardar tarjeta de circulación\n{error.Mensaje}", SivevOrigen.Captura);
                    ucAccesoConsulta1_CapturaCancelada(true);
                    return;
                } else {
                    // Si llegamos aquí, se guardó correctamente.
                    if (ucAccesoConsulta1.byMotivoAccesoId == 8 && _datosFisicoMecanica?.documentalAprobada == true) {
                        var rFM = await repo.SpAppCapturaConsultaSemovi2026Set(
                                cnn: connApp,
                                estacionId: _estacionId,
                                accesoId: _accesoId,
                                verificacionId: _verificacionId,
                                placa: txtPlaca.Text,
                                vin: ucVinModelo1.Vin,
                                modelo: (short)ucVinModelo1.Modelo,
                                tipoServicio: _datosFisicoMecanica.origen,
                                fechaTC: ucTarjetaCirculacion1.FechaTC,
                                testFM: _datosFisicoMecanica.documentalAprobada == true,
                                ConexionWs: true,
                                MensajeFM: _datosFisicoMecanica.mensaje,
                                Status: _datosFisicoMecanica.status is null or 0 ? null : (short?)_datosFisicoMecanica.status
                            );
                    }
                    MostrartpDocumentosAdicionales();
                    ucTarjetaCirculacion1.EsperarStore();

                    BuscarDocumentos();


                    SivevLogger.Information("Tarjeta de circulación\nLos datos se guardaron correctamente.", SivevOrigen.Captura);
                }
            } catch (Exception ex) {
                // Si hubo excepción, permitir corregir/reintentar.
                ucTarjetaCirculacion1.EsperarStore(true);
                ucTarjetaCirculacion1.EstablecerModoEdicion(true);
                Mostrar.Mensaje("Error al guardar tarjeta de circulación", ex.Message);
                SivevLogger.Error($"SpAppCapturaDatosSetAsync: {ex}", SivevOrigen.Captura);
            }
        }

        private void MostrartpDocumentosAdicionales() {
            if (!tcPrincipal.TabPages.Contains(tpDocumentosAdicionales)) {
                tcPrincipal.TabPages.Add(tpDocumentosAdicionales);
            }
            tcPrincipal.SelectedTab = tpDocumentosAdicionales;
        }
       
        private async Task<bool> RegistrarDocumentosAdicionalesAsync() {
            try {
                if (!ucDocumentosAdicionales1.TryObtenerDocumentos(out List<DocumentoAdicionalDto> documentos, out string mensaje)) {
                    Mostrar.Mensaje("Documentos adicionales", mensaje);
                    return false;
                }

                var repo = new SivevRepository();
                var connApp = _sesionCaptura?.Connection ?? throw new InvalidOperationException("No existe una sesión SQL activa.");

                foreach (var documento in documentos.Where(d => d.TipoDocumentoId != 14)) {

                    if (documento.Fecha.Date == new DateTime(1900, 1, 1)) {
                        Mostrar.Mensaje("Documentos adicionales", $"Debe capturar la fecha de {documento.TituloFolioDocumento}.");
                        return false;
                    }

                    var resultado = repo.SpAppCapturaDocumentoAdicionalSet(
                        cnn: connApp,
                        estacionId: _estacionId,
                        accesoId: _accesoId,
                        verificacionId: _verificacionId,
                        documentoId: documento.DocumentoId,
                        folio: documento.ValorReferencia.Trim(),
                        fecha: documento.Fecha,
                        noPresenta: false
                    );

                    if (resultado.MensajeId != 0) {
                        var error = await repo.MensajeIdSQL(connApp, $"Error en SpAppCapturaDocumentoAdicionalSet {resultado.MensajeId}", resultado.MensajeId);
                        Mostrar.Mensaje("Error al registrar documento adicional", error.Mensaje);
                        return false;
                    }
                }
                return true;
            } catch (Exception ex) {
                Mostrar.Mensaje("Error al registrar documentos adicionales",  ex.Message);
                SivevLogger.Error($"RegistrarDocumentosAdicionalesAsync: {ex}", SivevOrigen.Captura);
                return false;
            }
        }
        #endregion
        #region Ruta PDF
        ///*
        private async void ucEscaneoDocumentos1_GuardarClick(object? sender, EventArgs e) {
            try {
                ucEscaneoDocumentos1.VerificacionId = _verificacionId;
                ucEscaneoDocumentos1.RutaBase = _rutaDocumentos;
                ucEscaneoDocumentos1._placa = txtPlaca.Text.Trim();
                ucEscaneoDocumentos1._Version = _version;
                ucEscaneoDocumentos1._Verificentro = _CentroDomain;
                ucEscaneoDocumentos1._EstacionIp = _estacionIp;
                ucEscaneoDocumentos1.consultaFotocivicas = _datosFotocivicas;
                ucEscaneoDocumentos1.consultaCitas = _datosCitas;

                string ruta = ucEscaneoDocumentos1.GuardarPdf();

                var repo = new SivevRepository();
                var connApp = _sesionCaptura?.Connection ?? throw new InvalidOperationException("No existe una sesión SQL activa.");


                var r = await repo.SpAppCapturaObtenerLineaNew(
                        cnn: connApp,
                        estacionId: _estacionId,
                        accesoId: _accesoId,
                        verificacionId: _verificacionId
                    );

                if (r.MensajeId is not (0 or 53323)) {
                    var error = await repo.MensajeIdSQL(connApp,  $"Error en SpAppCapturaObtenerLineaNew {r.MensajeId}", r.MensajeId);
                    Mostrar.Mensaje("Error al Obtener Linea", error.Mensaje);
                    return;
                }


                txtLinea.Text = r.Data.Linea.ToString();
                Mostrar.Mensaje("Documento guardado", $"El documento se guardó correctamente\nNúmero de línea: {txtLinea.Text}");
                await repo.SpAppAccesoFinAsync(conn: connApp, _EstacionId: _estacionId, _AccesoId: _accesoId);

                await CerrarSesionCapturaAsync();


                CapturaFinalizada?.Invoke();
                
                    

                    

        } catch (Exception ex) {
                Mostrar.Mensaje("Error", $"No se pudo guardar el documento.\n\n{ex.Message}");
                SivevLogger.Error($"Error al guardar documento PDF: {ex}", SivevOrigen.Captura);
            }
        }
        //*/
        #endregion

        #endregion





        #region Cancelar prueba 
        private async Task CerrarSesionCapturaAsync() {
            if (_sesionCaptura is null)
                return;

            var sesion = _sesionCaptura;
            _sesionCaptura = null;

            await sesion.DisposeAsync();
        }


        private void ucAccesoConsulta1_CapturaCancelada(bool cancelar = true) {
            if (!cancelar)
                return;
            CancelacionSolicitada?.Invoke();
        }

        public async Task<bool> CancelarAccesoAsync(CancellationToken ct = default) {
            var repo = new SivevRepository();
            try {
                return await _sqlExecutor.EjecutarAsync(async connApp => {
                    var r = await repo.SpAppCapturaAbandona2026Async(
                        connApp,
                        uiAccesoId: _accesoId,
                        uiEstacionId: _estacionId,
                        uiVerificacionId: _verificacionId,
                        ct: ct
                    );

                    if (r.MensajeId != 0) {
                        var error = await repo.MensajeIdSQL(connApp,"SpAppCapturaAbandona2026Async", r.MensajeId);
                        var bitacora = Bitacora.ErroresSQL(
                            estacionId: _estacionId,
                            centro: _centro,
                            opcionMenuId: _opcionMenu,
                            descripcion: $"Error al cancelar captura: {error.Mensaje}",
                            codigoSql: r.MensajeId
                        );

                        await repo.SpSpAppBitacoraErroresSetAsync2026(connApp, bitacora, ct);

                        Mostrar.Mensaje("Cancelar captura", error.Mensaje);

                        //return false;
                    }
                    await repo.SpAppAccesoFinAsync(conn: connApp, _EstacionId: _estacionId, _AccesoId: _accesoId);
                    return true;
                }, ct);

            } catch (Exception ex) {
                SivevLogger.Error($"Error en CancelarAccesoAsync: {ex}", SivevOrigen.Captura);
                Mostrar.Mensaje("Error al cancelar captura", ex.Message);
                return false;
            }
        }

        #endregion

        #region Validar Vin
        private bool ValidarVIN(string vin, out char digitoCorrecto) {
            Dictionary<char, int> translit = new Dictionary<char, int>() {
                {'A',1},{'B',2},{'C',3},{'D',4},{'E',5},{'F',6},{'G',7},{'H',8},
                {'J',1},{'K',2},{'L',3},{'M',4},{'N',5},{'P',7},{'R',9},
                {'S',2},{'T',3},{'U',4},{'V',5},{'W',6},{'X',7},{'Y',8},{'Z',9},
                {'0',0},{'1',1},{'2',2},{'3',3},{'4',4},
                {'5',5},{'6',6},{'7',7},{'8',8},{'9',9}
            };
            int[] pesos = { 8, 7, 6, 5, 4, 3, 2, 10, 0, 9, 8, 7, 6, 5, 4, 3, 2 };

            if (vin.Length != 17)
                throw new ArgumentException("El VIN debe tener 17 caracteres.");

            int suma = 0;
            for (int i = 0; i < vin.Length; i++) {
                if (!translit.ContainsKey(vin[i]))
                    throw new ArgumentException($"Carácter inválido en VIN: {vin[i]}");

                suma += translit[vin[i]] * pesos[i];
            }
            int resto = suma % 11;
            digitoCorrecto = (resto == 10) ? 'X' : resto.ToString()[0];

            return vin[8] == digitoCorrecto;
        }
        #endregion

    }
}
