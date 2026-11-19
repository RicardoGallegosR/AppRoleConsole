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

            try {
                Cursor.Current = Cursors.WaitCursor;
                cbPET.Enabled = false;
                cbMotivoAcceso.Enabled = false;

                var respuestaCitas = await _verificentroApiService.ConsultarCitaAsync(Placa, _centro);

                var datosCitas = JsonSerializer.Deserialize<CitasDto>(
                    respuestaCitas, new JsonSerializerOptions {
                        PropertyNameCaseInsensitive = true
                    }
                );

                if (datosCitas == null) {
                    Mostrar.Mensaje("Error", "No fue posible interpretar la respuesta del servicio de citas.");
                    return;
                }

                CitasConsultada?.Invoke(datosCitas);

                lblStatusCitas.Text = datosCitas.existeCita switch {
                    true => $"Cita: {datosCitas.fechaCita} {datosCitas.horaCita}",

                    false => $"Sin cita para el centro: {datosCitas.centro}\n" +
                             $"Placa: {datosCitas.placa}\n{datosCitas.mensaje}",

                    null => "No fue posible obtener información del servicio web de citas."
                };

                ConsultaFotocivicasDto datosFotocivicas;
                string? respuestaFotocivicas = null;

                try {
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
                        $"Error HTTP {(int)ex.StatusCode.Value} al consultar SEDEMA: {ex.Message}",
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
                } catch (Exception ex) when (ex is HttpRequestException ||  ex is TaskCanceledException || ex is TimeoutException || ex is JsonException) {
                    SivevLogger.Error($"Error al consultar Finanzas: {ex.Message}", SivevOrigen.WebServicesCaptura);

                    datosFotocivicas = new ConsultaFotocivicasDto {
                        Placa = Placa,
                        ConexionWebSrv = 2, //por diccionario debe de ser 2
                        AdeudoTenencia = false,
                        AdeudoInfraccion = false,
                        AdeudoSancion = false,

                        Verifica = null,
                        // MensajeTenencia = "No fue posible establecer conexión con el servidor de Finanzas.",
                        MensajeTenencia = "No fue posible establecer conexión con el servidor de SEDEMA.",
                        Fotocivicas = new FotocivicasDto {
                            TieneAdeudo = false,
                            DebeAmonestaciones = false,
                            DebePresencial = false,
                            DebeEnLinea = false
                        }
                    };
                }

                ConfigurarEstadoAdeudo(lblStatusAmbientales, datosFotocivicas.AdeudoSancion, datosFotocivicas.ConexionWebSrv);
                ConfigurarEstadoAdeudo(lblStatusFotocivicas, datosFotocivicas.Fotocivicas?.TieneAdeudo, datosFotocivicas.ConexionWebSrv);
                ConfigurarEstadoAdeudo(lblStatusTenencias, datosFotocivicas.AdeudoTenencia, datosFotocivicas.ConexionWebSrv);
                ConfigurarEstadoAdeudo(lblStatusMonetarias, datosFotocivicas.AdeudoInfraccion, datosFotocivicas.ConexionWebSrv);

                FotocivicasConsultadas?.Invoke(this, datosFotocivicas);

            } catch (Exception ex) {
                SivevLogger.Error($"Ocurrió un error durante la consulta a citas:\n\n{ex.Message}", SivevOrigen.WebServicesCaptura);

                Mostrar.Mensaje("Error", $"Ocurrió un error durante la consulta citas:\n\n{ex.Message}");

            } finally {
                Cursor.Current = Cursors.Default;
                cbPET.Enabled = true;
                cbMotivoAcceso.Enabled = true;
            }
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
            if (cbMotivoAcceso.SelectedValue is byte motivoAccesoId && motivoAccesoId == 8) {

                panelFisicoMecanica(true);
                Cursor.Current = Cursors.WaitCursor;

                try {
                    var datosFM = await _verificentroApiService.ConsultarFisicoMecanicaAsync(Placa);

                    if (datosFM is null) {
                        throw new InvalidOperationException("No se pudo deserializar la respuesta de SEMOVI.");
                    }

                    lblStatusFM.Text = datosFM.documentalAprobada switch {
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

                } catch (Exception ex) {
                    lblStatusFM.Text = "No fue posible establecer conexión con el servidor de SEMOVI.";
                    SivevLogger.Error($"Error al consultar físico-mecánica: {ex}", SivevOrigen.WebServicesCaptura);

                } finally {
                    Cursor.Current = Cursors.Default;
                }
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