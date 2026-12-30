using Microsoft.Data.SqlClient;
using System.Data;
using System.Text.Json.Serialization;

namespace SQLSIVEV.Domain.Models {

    public sealed class SpAppRollClaveGetResult {
        public int ReturnCode { get; init; }
        public int MensajeId { get; init; }
        public short Resultado { get; init; }
        public string FuncionAplicacion { get; init; } = "";
        public string ClaveAcceso { get; init; } = "";
    }

    public enum ColorHumo : byte {
        Ninguno = 0,
        Azul = 1,
        Negro = 2,
        Blanco = 3
    }
    public class LecturaSbdDto {
        public DateTime Fecha { get; set; }
        public decimal voltaje { get; set; }
        public short? RPM { get; set; }
    }

    public class LecturaHumosDto {

        public Guid VerificacionId { get; set; }
        public Guid EstacionId { get; set; }

        // Resultado de la inspección visual
        public bool? TieneHumo { get; set; }
        public ColorHumo ColorHumo { get; set; }

        // Identificación del SBD del vehículo
        public bool TieneSBD { get; set; }
        public bool MuestreoCompleto { get; internal set; }
        public string VinObd { get; set; } = string.Empty;
        public string CalId { get; set; } = string.Empty;
        public string CVN { get; set; } = string.Empty;
        public byte? ProtocoloOBD { get; set; }

        // Identificación del lector
        public Guid LectorSbdId { get; set; }
        public string LectorSBD { get; set; } = string.Empty;
        public string NumeroSerieLector { get; set; } = string.Empty;
        public string FirmwareLector { get; set; } = string.Empty;

        // PIDs soportados
        public byte[]? PID0900 { get; set; }
        public byte[]? PID0100 { get; set; }
        public byte[]? PID0120 { get; set; }
        public byte[]? PID0140 { get; set; }

        // Lecturas de la prueba
        public List<LecturaSbdDto> Lecturas { get; set; } = new();
    }

    public sealed class CredencialExisteHuellaResult {
        public int MensajeId { get; init; }
        public short Resultado { get; init; }
        public bool ExisteHuella { get; init; }
        public byte[] Huella { get; init; } = Array.Empty<byte>();
    }

    #region Carga de Captura Centralizada
    public sealed class CombustibleDto {
        public byte CombustibleId { get; init; }
        public string Combustible { get; init; } = string.Empty;
        public decimal FactorCalculo { get; init; }
        public byte ModuloEquipoId { get; init; }
    }
    public sealed class StoreResult<T> {
        public int MensajeId { get; init; }
        public short ResultadoId { get; init; }
        public T Data { get; init; } = default!;
    }


    public sealed class BitacoraVisitasDto {
        public Guid BitacoraVisitaId { get; init; }
        public Guid EmpresaPersonaId { get; init; }
    }


    #region Bitacoras de accesos
    public sealed class CapturaIniciaResult {
        public int MensajeId { get; init; }
        public short ResultadoId { get; init; }

        public Guid? VerificacionId { get; init; }

        public byte TipoVerificacionId { get; init; }
        public byte EstadoId { get; init; }
    }
    #endregion

    #region Vin Modelo

    public sealed class CapturaVinModeloResult {
        public int MensajeId { get; init; }
        public short ResultadoId { get; init; }

        public short Modelo { get; init; }
        public int MarcaId { get; init; }
    }

    #endregion

    #region Targeta de Circulacion
    public sealed class EntidadesFederativasDto {
        public byte EntidadFederativaId { get; init; }
        public string EntidadFederativa { get; init; } = string.Empty;
        public string Abreviacion { get; init; } = string.Empty;
    }

    public sealed class MotivosAccesoDto {
        public byte MotivoAccesoId { get; init; }
        public string MotivoAcceso { get; init; } = string.Empty;
    }

    public class ResultadoFotocivicasApi {
        public byte ConexionWebSrv { get; init; }
        public string? Json { get; init; }
        public int? CodigoHttp { get; init; }
        public string? Error { get; init; }
    }

    public sealed class TiposDocumentosDto {
        public short TipoDocumentoId { get; init; }
        public string TipoDocumento { get; init; } = string.Empty;
    }

    public class ConsultaFotocivicasDto {
        public string? Placa { get; set; }

        public bool? AdeudoTenencia { get; set; }
        public bool? AdeudoSancion { get; set; }
        public bool? AdeudoInfraccion { get; set; }

        public bool? Verifica { get; set; }
        public bool? Taxi { get; set; }
        public byte ConexionWebSrv { get; set; } = 1;
        public string? MensajeTenencia { get; set; } = "DESCONOCIDO";

        public FotocivicasDto? Fotocivicas { get; set; }

        public List<EconomicaDto> Economicas { get; set; } = new();
        public List<SancionDto> Sanciones { get; set; } = new();
        public List<short> Tenencias { get; set; } = new();
    }
    public class FotocivicasDto {
        public int Puntos { get; set; } = 11;
        public bool? TieneAdeudo { get; set; }
        public bool? DebeAmonestaciones { get; set; }
        public bool? DebePresencial { get; set; }
        public bool? DebeEnLinea { get; set; }
    }
    public class EconomicaDto {
        public string? Folio { get; set; }
        public DateTime Fecha { get; set; }
        public string? Status { get; set; }
    }

    public class SancionDto {
        public string? Folio { get; set; }
        public DateTime Fecha { get; set; }
        public string? Status { get; set; }
    }

    public class CitasDto {
        public string placa { get; set; } = string.Empty;
        public string centro { get; set; } = string.Empty;
        public string codigoRespuesta { get; set; } = string.Empty;

        public bool? existeCita { get; set; }
        public bool? marcaAsistencia { get; set; }
        public string mensaje { get; set; } = string.Empty;

        public DateTime? fechaCita { get; set; }
        public TimeSpan? horaCita { get; set; }
    }



    public class FisicoMecanicaDto {
        public string placa { get; set; } = string.Empty;
        public bool? documentalAprobada { get; set; } = false;
        public string origen { get; set; } = string.Empty;
        public string mensaje { get; set; } = string.Empty;
        public short? status { get; set; }

    }

    public class RespuestaFisicoMecanicaDto {
        public DatosFisicoMecanicaDto? data { get; set; }
        public MetaFisicoMecanicaDto? meta { get; set; }
    }

    public class DatosFisicoMecanicaDto {
        [JsonPropertyName("aprobo_documental")]
        public bool? documentalAprobada { get; set; }

        public string origen { get; set; } = string.Empty;
    }

    public class MetaFisicoMecanicaDto {
        public string title { get; set; } = string.Empty;
        public short? status { get; set; }
    }

    public sealed class MarcasDto {
        public int MarcaId { get; init; }
        public string Marca { get; init; } = string.Empty;
        public byte TipoMarcaId { get; init; }
    }
    public sealed class SubmarcaDto {
        public int SubmarcaId { get; init; }
        public string Submarca { get; init; } = string.Empty;
    }
    public sealed class TiposAdeudosDto {
        public byte TipoAdeudoId { get; init; }
        public string TipoAdeudo { get; init; } = string.Empty;
    }

    public sealed class TiposLineasCapturaDto {
        public byte TipoLineaCapturaId { get; init; }
        public byte TipoAdeudoId { get; init; }
        public string TipoLineaCaptura { get; init; } = string.Empty;
        public byte Vigencia { get; init; }
        public string Mascara { get; init; } = string.Empty;
        public bool? Conciliable { get; init; }
        public bool? Verificable { get; init; }
        public string Url { get; init; } = string.Empty;
    }

    #region Verificacion Anterior
    public sealed class VerificacionAnteriorDto {
        public Guid VerificacionAntId { get; init; }
        public DateTime? Fecha { get; init; }
        public DateTime? Vencimiento { get; init; }
        public string Placa { get; init; } = string.Empty;
        public string Vin { get; init; } = string.Empty;
        public string Marca { get; init; } = string.Empty;
        public string SubMarca { get; init; } = string.Empty;
        public short Modelo { get; init; }
        public string Combustible { get; init; } = string.Empty;
        public int MarcaId { get; init; }
        public int SubMarcaId { get; init; }
        public byte CombustibleId { get; init; }
        public string Nombre { get; init; } = string.Empty;
        public string ApelPaterno { get; init; } = string.Empty;
        public string ApelMaterno { get; init; } = string.Empty;
        public string TarjetaFolio { get; init; } = string.Empty;
        public DateTime? TarjetaFecha { get; init; }
        public int CertificadoFolio { get; init; }
        public string Propietario => $"{Nombre} {ApelPaterno} {ApelMaterno}".Trim();
        public bool? EsPersonaFisica { get; init; }
        public string RazonSocial { get; init; } = string.Empty;

    }
    #endregion

    #region Captura de datos TC
    public sealed class SpAppCapturaDatosSetResult {
        public int MensajeId { get; init; }
        public short ResultadoId { get; init; }
    }
    #endregion

    #region Obtener linea captura
    public sealed class LineaCapturaDto {
        public Guid EstacionPruebaId { get; init; }
        public byte Linea { get; init; }
        public bool? BFM { get; init; }
    }
    #endregion


    #region Escaneres 
    public sealed class ScannerDeviceDto {
        public string Id { get; init; } = string.Empty;
        public string Nombre { get; init; } = string.Empty;
        public override string ToString() => Nombre;
    }
    #endregion



    #region Documentos Adicionales para el scaneo
    public sealed class DocumentoAdicionalDto {
        public Guid DocumentoId { get; init; }
        public int TipoDocumentoId { get; init; }
        public string TituloFolioDocumento { get; init; } = string.Empty;
        public string Referencia { get; init; } = string.Empty;
        public int TipoAdeudoId { get; init; }
        public Guid AdeudoId { get; init; }
        public bool? RequiereImagen { get; init; }

        // Campos de captura de la UI.
        // No vienen del GET actual.
        public string ValorReferencia { get; set; } = string.Empty;
        public DateTime Fecha { get; set; }
        public bool? NoPresenta { get; set; }
    }
    #endregion


    #region Documentos Adicionales para el scaneo
    public sealed class DocumentoAdicionalSetDto {
        public Guid DocumentoId { get; init; }
        public int TipoDocumentoId { get; init; }
        public string TituloFolioDocumento { get; init; } = string.Empty;
        public string Referencia { get; init; } = string.Empty;
        public int TipoAdeudoId { get; init; }
        public Guid AdeudoId { get; init; }
        public bool? RequiereImagen { get; init; }

        // Campos de captura de la UI.
        // No vienen del GET actual.
        public string ValorReferencia { get; set; } = string.Empty;
        public DateTime? Fecha { get; set; }
        public bool? NoPresenta { get; set; }
    }
    #endregion


    #endregion
    #endregion

    public sealed class SpAppChecaCpuResult {
        public int ReturnCode { get; init; }
        public int MensajeId { get; init; }
        public short Resultado { get; init; }
    }

    public sealed class SpBitacoraAplicacionesIniciaResult {
        public int ReturnCode { get; init; }
        public Guid BitacoraAplicacionId { get; init; }
    }

    public sealed class SpAppAccesoFin {
        public int iMensajeId { get; set; }
        public short siResultado { get; set; }
        public Guid uiEstacionId { get; set; }
        public Guid uiAccesoId { get; set; }
    }

    public sealed class SpAppProgramOnResult {
        public int ReturnCode { get; init; }
        public int MensajeId { get; init; }
        public short Resultado { get; init; }
    }

    public sealed class SpAppProgramOffResult {
        public int MensajeId { get; init; }
        public short Resultado { get; init; }
    }

    public sealed class AccesoIniciaResult {
        public short ReturnCode { get; set; }
        public int MensajeId { get; set; }
        public Guid AccesoId { get; set; }
    }

    public sealed class VerificacionVisualIniResult {
        public int MensajeId { get; set; }
        public short Resultado { get; set; }
        public Guid VerificacionId { get; set; }
        public byte ProtocoloVerificacionId { get; set; }
        public string PlacaId { get; set; } = "DESCONOCIDO";
    }


    public sealed class AccesoFinResult {
        public short Resultado { get; set; }
        public int MensajeId { get; set; }
        public int ReturnCode { get; set; }
        public bool? Ok => Resultado >= 0 && MensajeId == 0 && ReturnCode == 0;
    }

    public sealed class VerificacionPruebaObdFinaliza {
        public Guid VerificacionId { get; set; }
        public short ResultadoId { get; set; }
        public short CausaRechazoId { get; set; }
    }


    public sealed class SpAppBitacoraErroresSet {
        private const string ValorDesconocido = "DESCONOCIDO";

        // SALIDAS
        public int MensajeId { get; set; }
        public short Resultado { get; set; }

        // ENTRADAS
        public Guid EstacionId { get; set; } = Guid.Empty;
        public short Centro { get; set; }
        public string NombreCpu { get; set; } = ValorDesconocido;
        public short OpcionMenuId { get; set; } = 0;
        public DateTime FechaError { get; set; } = new DateTime(1900, 1, 1);
        public string Libreria { get; set; } = ValorDesconocido;
        public string Clase { get; set; } = ValorDesconocido;
        public string Metodo { get; set; } = ValorDesconocido;
        public int CodigoErrorSql { get; set; } = 0;
        public int CodigoError { get; set; } = 0;
        public string DescripcionError { get; set; } = ValorDesconocido;
        public int LineaCodigo { get; set; } = 0;
        public int LastDllError { get; set; } = 0;
        public string SourceError { get; set; } = ValorDesconocido;
    }


    public sealed class CapturaVisualItem {
        public short CapturaVisualId { get; set; }
        public string Elemento { get; set; } = "";
        public bool Despliegue { get; set; } = false;
    }

    public sealed class CapturaVisualGetResult {
        public short Resultado { get; set; }
        public int MensajeId { get; set; }
        public int ReturnCode { get; set; }
        public List<CapturaVisualItem> Items { get; } = new();
        public bool? Ok => Resultado >= 0 && MensajeId == 0 && ReturnCode == 0;
    }

    public sealed class AppTextoMensajeResult {
        public short Resultado { get; init; }
        public string Mensaje { get; init; } = "DESCONOCIDO";
        public int MensajeId { get; init; }
        public int ReturnCode { get; init; }
    }


    public sealed class CapturaInspeccionVisualNewSetResult {
        public int MensajeId { get; set; }
        public short Resultado { get; set; }
        public bool CheckObd { get; set; }
        public int ReturnCode { get; set; }
        public bool? Ok => Resultado >= 0 && ReturnCode == 0 && MensajeId == 0;
    }


    public sealed class CapturaInspeccionObdSetResult {
        public int MensajeId { get; set; }
        public short Resultado { get; set; }
        public int ReturnCode { get; set; }
        public bool Ok => Resultado >= 0 && ReturnCode == 0 && MensajeId == 0;
    }
    public sealed class ResultadoSql {
        public short Resultado { get; set; }
        public int MensajeId { get; set; }
    }
    public sealed class SpAppDatosVehiculoObdNewGet {
        public int MensajeId { get; set; } = 0;
        public int Resultado { get; set; } = 0;
        public Guid EstacionId { get; set; } = Guid.Empty;
        public Guid AccesoId { get; set; } = Guid.Empty;
        public Guid VerificacionId { get; set; } = Guid.Empty;
    }
    public sealed class SpAppDatosVehiculoObdNewSet {
        public int MensajeId { get; set; } = 0;
        public int Resultado { get; set; } = 0;
        public byte ResultadoObdId { get; set; } = 0;
        public string Marca { get; set; } = "";
        public string SubMarca { get; set; } = "";
        public string Modelo { get; set; } = "";
        public string DTCConfirmado { get; set; } = "";
        public string DTCPendiente { get; set; } = "";
        public string Protocolo { get; set; } = "";
    }

    public sealed class InspeccionObd2Set {
        public bool ConexionObd { get; set; } = false;
#if DEBUG
        public bool SimularHumosSinMonitores { get; internal set; }
#endif
        public string? VehiculoId { get; set; } = "DESCONOCIDO";
        public decimal? CCM { get; set; } = 0;
        public int? WarmUpsDesdeBorrado { get; set; }
        public byte? NEV { get; set; } = 0;
        public short? TR { get; set; } = 0;
        public string? ProtocoloObd { get; set; } = "DESCONOCIDO";
        public int Intentos { get; set; } = 0;
        public byte? Mil { get; set; }
        public byte? Fallas { get; set; }
        public string? CodigoError { get; set; } = "DESCONOCIDO";
        public string? CodigoErrorPendiente { get; set; } = "DESCONOCIDO";
        public string? CodigoErrorPermanente { get; set; } = "DESCONOCIDO";
        public byte? Sdciic { get; set; }
        public byte? Secc { get; set; }
        public byte? Sc { get; set; }
        public byte? Sso { get; set; }
        public byte? Sci { get; set; }
        public byte? Sccc { get; set; }
        public byte? Se { get; set; }
        public byte? Ssa { get; set; }
        public byte? Sfaa { get; set; }
        public byte? Scso { get; set; }
        public byte? Srge { get; set; }
        public byte? Spsa { get; set; }
        public byte? Sge { get; set; }
        public byte? Schnm { get; set; }
        public byte? Sfp { get; set; }
        public byte? Sscrron { get; set; }
        public decimal? STFT_B1 { get; set; } = 0;
        public decimal? LTFT_B1 { get; set; } = 0;
        public short? IAT { get; set; } = 0;
        public decimal? MAF { get; set; } = 0;
        public decimal? MafKgH { get; set; } = 0;
        public decimal? TPS { get; set; } = 0;
        public decimal? VoltsSwOff { get; set; } = 0;
        public decimal? VoltsSwOn { get; set; } = 0;
        public short? RpmOff { get; set; } = 0;
        public short? RpmOn { get; set; } = 0;
        public short? RpmCheck { get; set; } = 0;
        public bool? LeeMonitores { get; set; } = false;
        public bool? LeeDtc { get; set; } = false;
        public bool? LeeDtcPend { get; set; }
        public bool? LeeDtcPerm { get; set; }
        public bool? LeeVin { get; set; } = false;
        public short? CodigoProtocolo { get; set; }
        public short? VelVeh { get; set; } = 0;
        public decimal? AvanceEnc { get; set; } = 0;
        public decimal? Volt_O2 { get; set; } = 0;
        public decimal? Volt_O2_S2 { get; set; } = 0;
        public int? TiempoDeArranque { get; set; } = 0;
        public decimal? NivelComb { get; set; } = 0;
        public short? Pres_Baro { get; set; } = 0;
        public string? FuelType { get; set; } = "DESCONOCIDO";
        public byte? Combustible0151Id { get; set; } = 0;
        public int? Dist_MIL_On { get; set; }
        public int? Dist_Borrado_DTC { get; set; }
        public int? Tpo_MIL_On { get; set; }
        public int? Tpo_Borrado_DTC { get; set; }
        public byte? Combustible0907Id { get; set; } = 0;
        public string? Dir_ECU { get; set; } = "DESCONOCIDO";
        public int? EcuAddressInt { get; set; } = 0;
        public int? ID_Calib { get; set; } = 0;
        public string? IDs_Adic { get; set; } = "DESCONOCIDO";
        public string? NumVerifCalib { get; set; } = "DESCONOCIDO";
        public string? Lista_CVN { get; set; } = "DESCONOCIDO";
        public string? Est_Mon_DTC_Borrado { get; set; } = "DESCONOCIDO";
        public int? MotorTipoId { get; set; } = 0;
        public byte? Req_Emisiones { get; set; } = 0;
        public string? PIDS_Sup_01_20 { get; set; } = "DESCONOCIDO";
        public string? PIDS_Sup_21_40 { get; set; } = "DESCONOCIDO";
        public string? PIDS_Sup_41_60 { get; set; } = "DESCONOCIDO";

        public uint? Odometro { get; set; } = 0;
        public int? TiempoMotorEnMarchaSeg { get; set; } = 0;
        public int? ReadCvnMessageCount { get; set; } = 0;
        public string ReadCvnsRobusto { get; set; } = "DESCONOCIDO";
        public string TramaPid0101 { get; set; } = "DESCONOCIDO";
        /*
         Nuevos campos para la versión 
         */

        public string _VersionSoftware { get; set; } = "DESCONOCIDO";
        public decimal? _Lambda { get; set; } = 0;
        public decimal? _B2S1 { get; set; } = 0;
        public decimal? _B2S2 { get; set; } = 0;
        public decimal? _B1S1 { get; set; } = 0;
        public decimal? _B1S2 { get; set; } = 0;
        public decimal? _StftB2 { get; set; } = 0;
        public decimal? _LtftB2 { get; set; } = 0;
        public int? _EgtB1S1 { get; set; } = 0;
        public int? _EgtB1S2 { get; set; } = 0;
        public int? _EgtB2S1 { get; set; } = 0;
        public int? _EgtB2S2 { get; set; } = 0;
        public int? _Map { get; set; } = 0;
        public decimal? _B1S1_V { get; set; } = 0;
        public decimal? _B1S2_V { get; set; } = 0;
        public decimal? _B2S1_V { get; set; } = 0;
        public decimal? _B2S2_V { get; set; } = 0;
        public decimal? _RelativeAcceleratorPedalPosition { get; set; } = 0;
        public decimal? _AbsoluteLoadValue { get; set; } = 0;
        public int? _AmbientAirTemperature { get; set; } = 0;
        public int? _EngineOilTemperature { get; set; } = 0;
        public int? _EngineCoolantTemperature { get; set; } = 0;
        public int? _IntakeAirTemperature { get; set; } = 0;
        public string? Mensaje { get; set; } = "DESCONOCIDO";
        public int? MensajeId { get; set; } = 0;
    }

    public class EstacionEncontrada {
        public Guid EstacionId { get; set; } = Guid.Empty;
        public short CentroId { get; set; } = 0;
        public string Centro { get; set; } = string.Empty;
        public string Aplicacion { get; set; } = string.Empty;
    } 
    
}


