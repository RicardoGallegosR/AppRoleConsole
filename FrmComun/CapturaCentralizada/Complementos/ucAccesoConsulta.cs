//using DocumentFormat.OpenXml.Presentation;
using FrmComun.Utils;
using SQLSIVEV.Comun.Configuracion;
using SQLSIVEV.Comun.Servicios;
using SQLSIVEV.Domain.Models;
using SQLSIVEV.Infrastructure.Services;
using SQLSIVEV.Infrastructure.Sql;
using SQLSIVEV.Infrastructure.Utils;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace FrmComun.CapturaCentralizada.Complementos {
    public partial class ucAccesoConsulta : UserControl {
        private VerificentroApiConfig? _verificentroApiConfig;
        private string? _centro;
        public event Action<bool>? CapturaCancelada;
        public bool Captura { get; private set; } = false;
        private VerificentroApiService? _verificentroApiService;
        public event EventHandler<CrearVerificacionEventArgs>? CrearVerificacion;
        public AppRoleSqlExecutor _sqlExecutor;
        public event EventHandler<ConsultaFotocivicasDto>? FotocivicasConsultadas;
        public event Action<FisicoMecanicaDto>? FisicoMecanicaConsultada;
        public event Action<CitasDto>? CitasConsultada;
        public Guid _estacionId { get; set; }
        public Guid _accesoId { get; set; }
        public Guid _bitacoraVisitaId { get; set; }
        public string Placa { get; set; }

        public string Monetarias {
            get => lblStatusMonetarias.Text;
            set => lblStatusMonetarias.Text = value;
        }

        public string Ambientales {
            get => lblStatusAmbientales.Text;
            set => lblStatusAmbientales.Text = value;
        }

        public string Tenencias {
            get => lblStatusTenencias.Text;
            set => lblStatusTenencias.Text = value;
        }

        public string Fotocivicas {
            get => lblStatusFotocivicas.Text;
            set => lblStatusFotocivicas.Text = value;
        }
        public bool PET => cbPET.Checked;
        
        public int? MotivoAccesoId {
            get => cbMotivoAcceso.SelectedValue is int id ? id : null;
            set => cbMotivoAcceso.SelectedValue = value;
        }

        public byte? byMotivoAccesoId {
            get => cbMotivoAcceso.SelectedValue is byte id ? id : null;
            set => cbMotivoAcceso.SelectedValue = value;
        }

        public void RegistoActivado(bool flag = false) {
            cbPET.Enabled = flag;
            cbMotivoAcceso.Enabled = flag;
        }


        public ucAccesoConsulta() {
            InitializeComponent();
            btnCrearVerificacion.Click += btnCrearVerificacion_Click;

            panelFisicoMecanica();

            
        }

        public void Configurar(VerificentroApiConfig config, string Centro) {
            _verificentroApiConfig = config;
            _verificentroApiService = new VerificentroApiService(config);
            _centro = Centro;
        }

        public void HabilitarCrearVerificacion(bool flag = false) {
            btnCrearVerificacion.Enabled = flag;
            btnCrearVerificacion.Visible = flag;
        }
        public void HabilitarBotonBusqueda(bool flag = false) {
            ibServicios.Enabled = flag;
            ibServicios.Visible = flag;
        }
        
        public void MotivosAccesoDefecto(byte defecto = 9) {
            // Seleccionar por defecto MotivoAccesoId = 9 (VERIFICACIÓN VEHICULAR)
            cbMotivoAcceso.SelectedValue = defecto;
        }
        public void EnfocarMotivoAcceso() {
            BeginInvoke(() => {
                cbMotivoAcceso.Focus();
                cbMotivoAcceso.SelectAll();
            });
        }



        private void btnCrearVerificacion_Click(object? sender, EventArgs e) {
            var datos = new DatosInicioVerificacion();
            CrearVerificacion?.Invoke(this, new CrearVerificacionEventArgs(datos));
        }

        public void CargarMotivosAcceso(IEnumerable<MotivosAccesoDto> motivosAccesos) {
            cbMotivoAcceso.DataSource = null;
            cbMotivoAcceso.DisplayMember = nameof(MotivosAccesoDto.MotivoAcceso);
            cbMotivoAcceso.ValueMember = nameof(MotivosAccesoDto.MotivoAccesoId);
            cbMotivoAcceso.DataSource = motivosAccesos.ToList();
        }

        private async void ibServicios_Click(object sender, EventArgs e) {
            await ConsultarCitasYAdeudos();
        }


        public async Task ConsultarCitasYAdeudos() {
            if (_verificentroApiService == null) {
                Mostrar.Mensaje("Advertencia", "El servicio de Verificentro API no ha sido configurado.");
                return;
            }
            
            CitasDto datosCitas;
            try {
                Cursor.Current = Cursors.WaitCursor;
                cbPET.Enabled = false;
                cbMotivoAcceso.Enabled = false;

                var respuestaCitas = await _verificentroApiService.ConsultarCitaAsync(Placa, _centro);

                datosCitas = JsonSerializer.Deserialize<CitasDto>(
                    respuestaCitas, new JsonSerializerOptions {
                        PropertyNameCaseInsensitive = true
                    }
                ) ?? throw new JsonException("La respuesta del servicio de Citas es null.");
                
                lblStatusCitas.Text = datosCitas.existeCita switch {
                    true => $"Cita: {datosCitas.fechaCita} {datosCitas.horaCita}",

                    false => $"Sin cita para el centro: {datosCitas.centro}\n" +
                             $"Placa: {datosCitas.placa}\n{datosCitas.mensaje}",

                    null => $"No fue posible obtener información del servicio web de citas."
                };

            } catch (HttpRequestException ex) {
                SivevLogger.Error(
                    $"Error HTTP {(int?)ex.StatusCode} al consultar SEDEMA Citas: {ex.Message}",
                    SivevOrigen.WebServicesCaptura
                );

                datosCitas = new CitasDto {
                    placa = Placa,
                    centro = _centro,
                    codigoRespuesta = ex.StatusCode.HasValue ? ((int)ex.StatusCode.Value).ToString() : "SIN_RESPUESTA_HTTP",
                    existeCita = false,
                    marcaAsistencia = false,
                    mensaje = "No fue posible consultar el servicio de Citas.",
                    fechaCita = DateTime.Now,
                    horaCita = DateTime.Now.TimeOfDay
                };

                lblStatusCitas.Text = datosCitas.existeCita switch {
                    true => $"Cita: {datosCitas.fechaCita} {datosCitas.horaCita}",

                    false => $"Sin cita para el centro: {datosCitas.centro}\n" +
                             $"Placa: {datosCitas.placa}\n{datosCitas.mensaje}",

                    null => $"No fue posible obtener información del servicio web de citas.\nError: {ex.StatusCode}"
                };
            } catch (Exception ex) when ( ex is TaskCanceledException || ex is TimeoutException || ex is JsonException) {
                SivevLogger.Error( $"Error al consultar Citas: {ex.Message}", SivevOrigen.WebServicesCaptura);
                bool esTimeout = ex is TimeoutException;

                datosCitas = new CitasDto {
                    placa = Placa,
                    centro = _centro,
                    codigoRespuesta = esTimeout ? "TIMEOUT" : $"{ex.HResult}",
                    existeCita = false,
                    marcaAsistencia = false,
                    mensaje = esTimeout
                        ? "El servicio de Citas superó el tiempo máximo de espera de 7 segundos.\nTIMEOUT"
                        : "No fue posible obtener información del servicio de Citas.\nERROR_CONSULTA",
                    fechaCita = DateTime.Now,
                    horaCita = DateTime.Now.TimeOfDay
                };

            } catch (Exception ex) {
                SivevLogger.Error(
                    $"Error inesperado al consultar Citas: {ex}",
                    SivevOrigen.WebServicesCaptura
                );

                datosCitas = new CitasDto {
                    placa = Placa,
                    centro = _centro,
                    codigoRespuesta = "ERROR_INTERNO",
                    existeCita = false,
                    marcaAsistencia = false,
                    mensaje = "Ocurrió un error inesperado al consultar Citas.",
                    fechaCita = DateTime.Now,
                    horaCita = DateTime.Now.TimeOfDay
                };
            }
            CitasConsultada?.Invoke(datosCitas);
            
            


            ConsultaFotocivicasDto datosFotocivicas;
            string? respuestaFotocivicas = null;

            try {

                Cursor.Current = Cursors.Default;
                cbPET.Enabled = true;
                cbMotivoAcceso.Enabled = true;

                respuestaFotocivicas = await _verificentroApiService.ConsultarFotocivicasAsync(Placa);

                if (string.IsNullOrWhiteSpace(respuestaFotocivicas))
                    throw new JsonException("La respuesta del servicio de Finanzas está vacía.");

                datosFotocivicas = JsonSerializer.Deserialize<ConsultaFotocivicasDto>(
                    respuestaFotocivicas,
                    new JsonSerializerOptions {
                        PropertyNameCaseInsensitive = true,
                        NumberHandling = JsonNumberHandling.AllowReadingFromString
                    }
                ) ?? throw new JsonException("La respuesta del servicio de Finanzas es null.");

                datosFotocivicas.ConexionWebSrv = 1;
            } catch (HttpRequestException ex) when (ex.StatusCode == HttpStatusCode.ServiceUnavailable || ex.StatusCode == HttpStatusCode.InternalServerError) {
                SivevLogger.Error(
                    $"Error HTTP {(int)ex.StatusCode.Value} al consultar SEDEMA Finanzas: {ex.Message}",
                    SivevOrigen.WebServicesCaptura
                );

                datosFotocivicas = new ConsultaFotocivicasDto {
                    Placa = Placa,
                    ConexionWebSrv = 3,
                    AdeudoTenencia = false,
                    AdeudoInfraccion = false,
                    AdeudoSancion = false,
                    Verifica = null,
                    // MensajeTenencia = "No fue posible establecer conexión con el servidor de SEDEMA.",
                    MensajeTenencia = "No fue posible establecer conexión con el servidor de Finanzas.",
                    Fotocivicas = new FotocivicasDto {
                        TieneAdeudo = false,
                        DebeAmonestaciones = false,
                        DebePresencial = false,
                        DebeEnLinea = false
                    }
                };
            } catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is TimeoutException || ex is JsonException) {
                SivevLogger.Error($"Error al consultar Finanzas: {ex.Message}", SivevOrigen.WebServicesCaptura);
                
                bool esTimeout = ex is TimeoutException;

                datosFotocivicas = new ConsultaFotocivicasDto {
                    Placa = Placa,
                    ConexionWebSrv = 2, //por diccionario debe de ser 2
                    AdeudoTenencia = false,
                    AdeudoInfraccion = false,
                    AdeudoSancion = false,

                    Verifica = null,
                    // MensajeTenencia = "No fue posible establecer conexión con el servidor de Finanzas.",
                    MensajeTenencia = esTimeout
                        ? "El servicio de Finanzas superó el tiempo máximo de espera de 7 segundos.\nTIMEOUT"
                        : "No fue posible establecer conexión con el servidor de Finanzas.\nERROR_CONSULTA",

                    Fotocivicas = new FotocivicasDto {
                        TieneAdeudo = false,
                        DebeAmonestaciones = false,
                        DebePresencial = false,
                        DebeEnLinea = false
                    }
                };
            } finally {
                Cursor.Current = Cursors.Default;
                cbPET.Enabled = true;
                cbMotivoAcceso.Enabled = true;
            }

            ConfigurarEstadoAdeudo(lblStatusAmbientales, datosFotocivicas.AdeudoSancion, datosFotocivicas.ConexionWebSrv);
            ConfigurarEstadoAdeudo(lblStatusFotocivicas, datosFotocivicas.Fotocivicas?.TieneAdeudo, datosFotocivicas.ConexionWebSrv);
            ConfigurarEstadoAdeudo(lblStatusTenencias, datosFotocivicas.AdeudoTenencia, datosFotocivicas.ConexionWebSrv);
            ConfigurarEstadoAdeudo(lblStatusMonetarias, datosFotocivicas.AdeudoInfraccion, datosFotocivicas.ConexionWebSrv);

            FotocivicasConsultadas?.Invoke(this, datosFotocivicas);
        }
        private static void ConfigurarEstadoAdeudo(Label label, bool? tieneAdeudo, byte conexionWebSrv) {

            // Si no hubo conexión, ignoramos el valor del adeudo
            if (conexionWebSrv != 1) {
                label.Text = conexionWebSrv switch {
                    2 => "Sin conexión con SEDEMA",
                    3 => "Sin conexión con Finanzas",
                    _ => "Sin conexión"
                };
                label.ForeColor = Color.Black;
            } else {
                label.Text = tieneAdeudo switch {
                    true => "Con adeudo",
                    false => "Sin adeudo",
                    null => "Sin información"
                };

                label.ForeColor = tieneAdeudo switch {
                    true => Color.Crimson,
                    false => Color.SteelBlue,
                    null => Color.Black
                };
            }

            label.Font = new Font(label.Font, FontStyle.Bold);
        }
        private async void cbMotivoAcceso_SelectionChangeCommitted(object sender, EventArgs e) {
            if (cbMotivoAcceso.SelectedValue is not byte motivoActual || motivoActual != 8)
                return;

            if (cbMotivoAcceso.SelectedValue is byte motivoAccesoId && motivoAccesoId == 8) {

                panelFisicoMecanica(true);
                Cursor.Current = Cursors.WaitCursor;
                FisicoMecanicaDto datosFM = new() {
                    placa = Placa,
                    documentalAprobada = false,
                    origen = "DESCONOCIDO",
                    mensaje = "No fue posible consultar el servicio de Físico-Mecánica.",
                    status = 0
                };
                try {
                    datosFM = await _verificentroApiService.ConsultarFisicoMecanicaAsync(Placa)  ?? throw new JsonException("No se pudo deserializar la respuesta de SEMOVI.");

                } catch (HttpRequestException ex) {
                    SivevLogger.Error($"Error HTTP {(int?)ex.StatusCode} al consultar Físico-Mecánica: {ex.Message}", SivevOrigen.WebServicesCaptura);
                    datosFM.mensaje = $"No fue posible consultar el servicio de Físico-Mecánica.\nError HTTP: {(int?)ex.StatusCode}";
                    datosFM.status = ex.StatusCode.HasValue ? (short)ex.StatusCode.Value : (short)0;
                } catch (TimeoutException ex) {
                    datosFM.mensaje = $"El servicio de Físico-Mecánica superó el tiempo máximo de espera de 7 segundos.\nTIMEOUT";
                    datosFM.status = 408; // Código interno para timeout del cliente
                } catch (TaskCanceledException ex) {
                    SivevLogger.Error($"Consulta de Físico-Mecánica cancelada: {ex.Message}", SivevOrigen.WebServicesCaptura);
                    datosFM.mensaje = $"La consulta de Físico-Mecánica fue cancelada.";
                    datosFM.status = 408; // Código interno para timeout del cliente

                } catch (JsonException ex) {
                    SivevLogger.Error($"Respuesta JSON inválida de Físico-Mecánica: {ex.Message}", SivevOrigen.WebServicesCaptura);
                    datosFM.mensaje = $"El servicio de Físico-Mecánica devolvió información inválida.";
                    datosFM.status = 400; // Bad Request
                } catch (Exception ex) {
                    SivevLogger.Error($"Error inesperado al consultar Físico-Mecánica: {ex}", SivevOrigen.WebServicesCaptura);
                    datosFM.mensaje = $"No fue posible establecer conexión con el servidor de SEMOVI.\nERROR_INTERNO";
                    datosFM.status = 500; // Internal Server Error
                } finally {
                    Cursor.Current = Cursors.Default;
                }
                lblStatusFM.Text = datosFM.status == 0 || datosFM.status >= 400  ? datosFM.mensaje : datosFM.documentalAprobada switch {
                    true =>
                        $"Origen: {datosFM.origen ?? "DESCONOCIDO"}\n" +
                        $"Placa: {datosFM.placa}\n" +
                        $"Mensaje: {datosFM.mensaje ?? "Revista documental aprobada."}",

                    false =>
                        $"Placa: {datosFM.placa}\n" +
                        "La placa no cuenta con revista documental aprobada.",

                    null =>
                        $"Placa: {datosFM.placa}\n" +
                        "No fue posible obtener el resultado de la consulta."
                };
                FisicoMecanicaConsultada?.Invoke(datosFM);
            } else {
                panelFisicoMecanica();
            }
        }

        private void panelFisicoMecanica(bool flags = false) {
            pnlFM.Visible = flags;
            pnlFM.Enabled = flags;
            if (flags) {
                cbPET.Checked = false;
                cbPET.Enabled = false;
            } else {
                cbPET.Enabled = true;
            }
            
            
        }
        
    }
}