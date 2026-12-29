using SQLSIVEV.Domain.Models;
using SQLSIVEV.Infrastructure.Utils;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using static SQLSIVEV.Infrastructure.Devices.Obd.Elm327;

namespace SQLSIVEV.Infrastructure.Devices.Obd {
    /// <summary>
    /// Adquisición de datos para la inspección visual de humos.
    /// Una sesión conserva el mismo lector abierto desde PrepararAsync hasta
    /// SpSetHumosAsync. El resultado visual y la persistencia corresponden al llamador.
    /// </summary>
    public sealed class Humos : IAsyncDisposable {
        public const int DuracionSegundos = 30;
        public const int IntervaloMuestreoMs = 500;
        public const int MuestrasObjetivo = DuracionSegundos * 1000 / IntervaloMuestreoMs;
        public const short RpmMinima = 2250;
        public const short RpmMaxima = 2750;

        public static bool? RpmEnRango(short? rpm)
            => rpm.HasValue ? rpm.Value >= RpmMinima && rpm.Value <= RpmMaxima : (bool?)null;

        private readonly IObdLogger? _logger;
        private readonly int _baud;
        private readonly int _readTimeoutMs;
        private readonly int _writeTimeoutMs;

        // Solo una operación puede usar el puerto en un momento dado.
        private readonly SemaphoreSlim _operacion = new(1, 1);
        private int _disposed;
        private Elm327? _elm;
        private LecturaHumosDto? _lectura;

        public Humos(IObdLogger? logger = null, int baud = 38400, int readTimeoutMs = 6000, int writeTimeoutMs = 1200) {
            _logger = logger;
            _baud = baud;
            _readTimeoutMs = readTimeoutMs;
            _writeTimeoutMs = writeTimeoutMs;
        }

        #region Detección del lector

        private static int ExtraerNumeroPuerto(string puerto) {
            var numeros = new string(puerto.Where(char.IsDigit).ToArray());
            return int.TryParse(numeros, out int n) ? n : int.MaxValue;
        }

        private static bool EsIdentificacionObd(string? identificacion) {
            if (string.IsNullOrWhiteSpace(identificacion))
                return false;

            return identificacion.StartsWith("ELM327", StringComparison.OrdinalIgnoreCase)
                || identificacion.StartsWith("STN", StringComparison.OrdinalIgnoreCase)
                || identificacion.StartsWith("OBDLink", StringComparison.OrdinalIgnoreCase);
        }

        private (Elm327 Lector, string Puerto) AbrirLector(string? puertoConfigurado, IProgress<string>? progreso, CancellationToken ct) {

            // En producción se recomienda suministrar el COM del lector autorizado.
            // Si se especifica uno y falla, NO se usa otro puerto silenciosamente.
            string[] puertos = string.IsNullOrWhiteSpace(puertoConfigurado)
                ? Elm327.GetPorts().OrderBy(ExtraerNumeroPuerto).ToArray()
                : new[] { puertoConfigurado.Trim() };

            if (puertos.Length == 0)
                throw new InvalidOperationException("No hay puertos COM disponibles.");

            var errores = new List<string>();

            foreach (string puerto in puertos) {
                ct.ThrowIfCancellationRequested();
                progreso?.Report($"Buscando lector SBD en {puerto}...");

                var elm = new Elm327(portName: puerto, baud: _baud,readTimeoutMs: _readTimeoutMs,writeTimeoutMs: _writeTimeoutMs, logger: _logger);

                bool conservar = false;

                try {
                    elm.Open();
                    if (ct.WaitHandle.WaitOne(200))
                        ct.ThrowIfCancellationRequested();

                    // Despertar el adaptador. El resultado de Probe no confirma identidad.
                    _ = Consultar(() => elm.Probe(1000), ct);

                    // Preguntar por la identidad en vez de considerar '>' o el eco ATI
                    // como una respuesta válida. No reiniciar equipos desconocidos.
                    string? identificacion = Consultar(
                        () => elm.ReadAdapterElmVersion(1800), ct);

                    if (!EsIdentificacionObd(identificacion)) {
                        errores.Add($"{puerto}: identificación OBD no reconocida.");
                        continue;
                    }

                    conservar = true;
                    return (elm, puerto);

                } catch (OperationCanceledException) {
                    throw;

                } catch (Exception ex) {
                    errores.Add($"{puerto}: {ex.Message}");
                    SivevLogger.Warning($"Humos. Falló puerto {puerto}: {ex.Message}", SivevOrigen.LectorOBD);

                } finally {
                    if (!conservar)
                        elm.Dispose();
                }
            }

            throw new InvalidOperationException(
                "No se encontró un lector SBD compatible. " +
                string.Join(" | ", errores));
        }

        #endregion

        #region Identificación previa a la prueba

        /// <summary>
        /// Abre el lector, obtiene su identidad y las firmas de PIDs del vehículo.
        /// Llamar ANTES de iniciar el cronómetro de muestreo.
        /// El Guid del lector debe provenir del catálogo de equipos autorizados.
        /// </summary>
        public Task<LecturaHumosDto> PrepararAsync(Guid estacionId, Guid verificacionId, Guid lectorSbdId, string? puerto = null, IProgress<string>? progreso = null, CancellationToken ct = default) {

            return EjecutarAsync(() => {
                if (_elm != null)
                    throw new InvalidOperationException("Ya existe una sesión de humos preparada.");

                if (estacionId == Guid.Empty)
                    throw new ArgumentException("Estación inválida.", nameof(estacionId));

                if (verificacionId == Guid.Empty)
                    throw new ArgumentException("Verificación inválida.", nameof(verificacionId));

                var dto = new LecturaHumosDto {
                    EstacionId = estacionId,
                    VerificacionId = verificacionId,
                    LectorSbdId = lectorSbdId
                };

                try {
                    var conexion = AbrirLector(puerto, progreso, ct);
                    _elm = conexion.Lector;
                    var elm = conexion.Lector;

                    SivevLogger.Information($"Humos. Lector detectado en {conexion.Puerto}.", SivevOrigen.LectorOBD);
                    progreso?.Report("Inicializando lector SBD...");
                    Consultar(() => { elm.Initialize(showHeaders: false); return true; }, ct);

                    LeerIdentificacionLector(elm, dto, progreso, ct);
                    LeerIdentificacionVehiculo(elm, dto, progreso, ct);

                    // Algunos métodos de modo 09 activan los headers CAN.
                    // Dejar el formato listo para las lecturas posteriores de RPM.
                    string headers = Consultar(() => elm.ExecRaw("ATH0", 1500), ct);

                    if (!headers.Split(new[] { '\r', '\n', '>' }, StringSplitOptions.RemoveEmptyEntries).Any(s => s.Trim().Equals("OK", StringComparison.OrdinalIgnoreCase))) {
                        throw new InvalidOperationException("El lector no confirmó ATH0.");
                    }

                    _lectura = dto;

                    progreso?.Report(dto.TieneSBD
                        ? "Identificación SBD terminada. Listo para iniciar la prueba."
                        : "Sin respuesta válida a 0100. No hay RPM OBD disponibles.");

                    return dto;

                } catch (OperationCanceledException) {
                    CerrarSesion();
                    throw;

                } catch (Exception ex) {
                    CerrarSesion();
                    SivevLogger.Error($"Humos. Error preparando la prueba: {ex.Message}", SivevOrigen.LectorOBD);
                    throw;
                }
            }, ct);
        }

        private static void LeerIdentificacionLector(Elm327 elm, LecturaHumosDto dto, IProgress<string>? progreso, CancellationToken ct) {
            progreso?.Report("Identificando lector y firmware...");
            dto.FirmwareLector = Consultar(() => elm.ReadAdapterFirmware(), ct) ?? string.Empty;
            if (string.IsNullOrWhiteSpace(dto.FirmwareLector))
                throw new InvalidOperationException("No se pudo identificar el firmware del lector.");

            bool esStn = dto.FirmwareLector.StartsWith("STN", StringComparison.OrdinalIgnoreCase);
            dto.LectorSBD = (esStn ? Consultar(() => elm.ReadAdapterHardwareId(), ct) : null)
                ?? Consultar(() => elm.ReadAdapterDescription(), ct)
                ?? dto.FirmwareLector;

            dto.NumeroSerieLector = esStn
                ? Consultar(() => elm.ReadAdapterSerialNumber(), ct) ?? string.Empty
                : string.Empty;

            // AT@2 es un identificador programado; no asumir que es una serie de fábrica.
            // El logger de Elm327 conserva la respuesta TX/RX sin cambiar el DTO ni SQL.
            _ = Consultar(() => elm.ReadAdapterIdentifier(), ct);

            if (dto.LectorSbdId == Guid.Empty)
                SivevLogger.Warning("Humos. Lector sin identificador del catálogo autorizado.");

            if (string.IsNullOrWhiteSpace(dto.NumeroSerieLector))
                SivevLogger.Warning("Humos. No se obtuvo un número de serie de fábrica del lector.");
        }

        private static void LeerIdentificacionVehiculo(Elm327 elm, LecturaHumosDto dto, IProgress<string>? progreso, CancellationToken ct) {

            progreso?.Report("Identificando protocolo y PIDs soportados...");

            // null = sin respuesta válida; una máscara de cuatro ceros sí es una respuesta.
            dto.PID0100 = Consultar(() => elm.ReadSupportedPidsMask("0100", 10000), ct);
            dto.TieneSBD = dto.PID0100 != null;

            if (!dto.TieneSBD) {
                SivevLogger.Warning("Humos. Lector presente, pero el vehículo no respondió válidamente a 0100.");
                return;
            }

            var protocolo = Consultar(() => elm.ReadProtocolInfo(), ct);
            dto.ProtocoloOBD = protocolo?.Codigo;

            SivevLogger.Information($"Humos. Protocolo OBD: {protocolo?.CodigoRaw ?? "No determinado"}.", SivevOrigen.LectorOBD);

            if (Elm327.IsPidSupported(dto.PID0100, 0x20, 0x01) == true)
                dto.PID0120 = Consultar(() => elm.ReadSupportedPidsMask("0120"), ct);

            if (Elm327.IsPidSupported(dto.PID0120, 0x40, 0x21) == true)
                dto.PID0140 = Consultar(() => elm.ReadSupportedPidsMask("0140"), ct);

            dto.PID0900 = Consultar(() => elm.ReadSupportedPidsMask("0900"), ct);

            progreso?.Report("Consultando VIN, CAL ID y CVN...");

            if (Elm327.IsPidSupported(dto.PID0900, 0x02, 0x01) == true)
                dto.VinObd = Consultar(() => elm.ReadVin(), ct) ?? string.Empty;

            if (Elm327.IsPidSupported(dto.PID0900, 0x04, 0x01) == true)
                dto.CalId = string.Join(" || ",
                    Consultar(() => elm.ReadCalibrationIds(), ct));

            if (Elm327.IsPidSupported(dto.PID0900, 0x06, 0x01) == true) {
                int? cantidadCvn = null;

                if (Elm327.IsPidSupported(dto.PID0900, 0x05, 0x01) == true)
                    cantidadCvn = Consultar(() => elm.ReadCvnMessageCount(), ct);

                dto.CVN = Consultar(() => elm.ReadCvnsRobusto(cantidadCvn), ct);
            }
        }

        #endregion

        #region Adquisición de RPM y voltaje

        /// <summary>
        /// Lectura en vivo previa a la prueba. No se agrega a dto.Lecturas.
        /// Detener el sondeo y esperar su conclusión antes de SpSetHumosAsync.
        /// </summary>
        public Task<(short? RPM, decimal? Voltaje)> LeerActualAsync(CancellationToken ct = default) {
            return EjecutarAsync(() => {
                var elm = _elm ?? throw new InvalidOperationException("Primero ejecuta PrepararAsync.");
                var dto = _lectura ?? throw new InvalidOperationException("No hay una sesión preparada.");
                short? rpm = SoportaRpm(dto) ? Consultar(() => elm.ReadRpmShort(), ct) : null;
                decimal? voltaje = Consultar(() => elm.ReadVoltageDecimal(), ct);
                return (RPM: rpm, Voltaje: voltaje);
            }, ct);
        }

        private static bool SoportaRpm(LecturaHumosDto dto)
            => dto.TieneSBD && Elm327.IsPidSupported(dto.PID0100, 0x0C, 0x01) == true;

        /// <summary>
        /// Ejecutar cuando comience la fase de medición, después de PrepararAsync.
        /// Ventana fija de 30 segundos; objetivo de 2 muestras por segundo (60).
        /// No califica el resultado visual ni guarda en SQL.
        /// </summary>
        public Task<LecturaHumosDto> SpSetHumosAsync(IProgress<string>? progreso = null, IProgress<int>? porcentaje = null, IProgress<short?>? rpmProgress = null, IProgress<decimal?>? batteryProgress = null, CancellationToken ct = default,
            IProgress<long>? inicioMuestreo = null, IProgress<int>? muestrasProgress = null) {
            return EjecutarAsync(() => {
                var elm = _elm ?? throw new InvalidOperationException("Primero ejecuta PrepararAsync.");
                var dto = _lectura ?? throw new InvalidOperationException("No hay una lectura de humos preparada.");

                try {
                    TomarLecturas(elm, dto, progreso, porcentaje, rpmProgress, batteryProgress,
                        ct, inicioMuestreo, muestrasProgress);
                    return dto;

                } catch (OperationCanceledException) {
                    SivevLogger.Warning("Humos. Muestreo cancelado; no se debe tratar como prueba completa.", SivevOrigen.Humos);
                    throw;

                } catch (Exception ex) {
                    SivevLogger.Error($"Humos. Error durante el muestreo: {ex.Message}", SivevOrigen.Humos);
                    throw;

                } finally {
                    CerrarSesion();
                }
            }, ct);
        }

        private static void TomarLecturas(Elm327 elm, LecturaHumosDto dto, IProgress<string>? progreso, IProgress<int>? porcentaje, IProgress<short?>? rpmProgress, IProgress<decimal?>? batteryProgress, CancellationToken ct,
            IProgress<long>? inicioMuestreo, IProgress<int>? muestrasProgress) {

            const int duracionMs = DuracionSegundos * 1000;
            const int intervaloMs = IntervaloMuestreoMs;

            bool soportaRpm = SoportaRpm(dto);
            dto.Lecturas.Clear();

            int intentos = 0, sinVoltaje = 0, rpmValidas = 0, rpmEnRango = 0;
            int fueraVentana = 0;
            long duracionAcumuladaMs = 0, cicloMaximoMs = 0;

            porcentaje?.Report(0);
            muestrasProgress?.Report(0);
            progreso?.Report(soportaRpm
                ? "Iniciando lectura de RPM y voltaje (objetivo 2 Hz)."
                : "RPM no disponible mediante OBD; se intentará obtener voltaje.");

            ct.ThrowIfCancellationRequested();

            // Una sola referencia monotónica para el backend y el reloj del UserControl.
            long marcaInicio = Stopwatch.GetTimestamp();
            long TranscurridoMs() => (long)Stopwatch.GetElapsedTime(marcaInicio).TotalMilliseconds;
            inicioMuestreo?.Report(marcaInicio);

            while (TranscurridoMs() < duracionMs && intentos < MuestrasObjetivo) {
                ct.ThrowIfCancellationRequested();
                long inicioCiclo = TranscurridoMs();
                intentos++;

                // El puerto es serial: no ejecutar 010C y ATRV simultáneamente.
                short? rpm = soportaRpm ? Consultar(() => elm.ReadRpmShort(), ct) : null;

                // No iniciar otra consulta después del plazo.
                if (TranscurridoMs() >= duracionMs) {
                    fueraVentana++;
                    break;
                }

                decimal? voltaje = Consultar(() => elm.ReadVoltageDecimal(), ct);
                DateTime fechaLectura = DateTime.Now;
                long finCiclo = TranscurridoMs();

                // Una respuesta tardía no se guarda como parte de los 30 segundos.
                if (finCiclo >= duracionMs) {
                    fueraVentana++;
                    break;
                }

                long duracionCiclo = finCiclo - inicioCiclo;
                duracionAcumuladaMs += duracionCiclo;
                cicloMaximoMs = Math.Max(cicloMaximoMs, duracionCiclo);

                rpmProgress?.Report(rpm);
                batteryProgress?.Report(voltaje);

                // El DTO actual exige voltaje decimal. No inventar 0 V.
                // RPM sí puede quedar null; nunca sustituir una muestra faltante.
                if (voltaje.HasValue && voltaje.Value >= 0m && voltaje.Value <= 999.999m) {
                    dto.Lecturas.Add(new LecturaSbdDto {
                        Fecha = fechaLectura,
                        RPM = rpm,
                        voltaje = decimal.Round(voltaje.Value, 3)
                    });

                    if (rpm.HasValue) {
                        rpmValidas++;
                        if (RpmEnRango(rpm) == true)
                            rpmEnRango++;
                    }

                    muestrasProgress?.Report(dto.Lecturas.Count);
                } else {
                    sinVoltaje++;
                    SivevLogger.Warning(
                        $"Humos. Muestra omitida por voltaje ausente o inválido. RPM: {rpm?.ToString() ?? "NULL"}.",
                        SivevOrigen.Humos);
                }

                porcentaje?.Report((int)Math.Min(99, TranscurridoMs() * 100L / duracionMs));

                // Frecuencia máxima objetivo: un nuevo intento cada 500 ms.
                // Restar el tiempo de comunicación. Si tardó más de 500 ms, no
                // lanzar comandos en paralelo ni acumular intentos pendientes.
                long siguienteCiclo = Math.Min(duracionMs, inicioCiclo + intervaloMs);
                int espera = (int)Math.Max(0, siguienteCiclo - TranscurridoMs());

                if (espera > 0 && ct.WaitHandle.WaitOne(espera))
                    ct.ThrowIfCancellationRequested();
            }

            // Aunque se alcancen los 60 intentos, respetar la ventana de 30 s.
            int esperaFinal = (int)Math.Max(0, duracionMs - TranscurridoMs());
            if (esperaFinal > 0 && ct.WaitHandle.WaitOne(esperaFinal))
                ct.ThrowIfCancellationRequested();

            ct.ThrowIfCancellationRequested();
            porcentaje?.Report(100);

            int ciclosCompletos = intentos - fueraVentana;
            double promedioMs = ciclosCompletos > 0
                ? (double)duracionAcumuladaMs / ciclosCompletos
                : 0;

            string resumen = $"Muestreo terminado. Objetivo: {MuestrasObjetivo}; " +
                $"intentos: {intentos}; filas: {dto.Lecturas.Count}; " +
                $"RPM válidas registradas: {rpmValidas}; en rango: {rpmEnRango}; " +
                $"sin voltaje: {sinVoltaje}; fuera de ventana: {fueraVentana}; " +
                $"ciclo medio: {promedioMs:0} ms; máximo: {cicloMaximoMs} ms.";

            SivevLogger.Information($"Humos. {resumen}", SivevOrigen.Humos);

            if (dto.Lecturas.Count < MuestrasObjetivo)
                SivevLogger.Warning(
                    $"Humos. Se obtuvieron {dto.Lecturas.Count} de {MuestrasObjetivo} muestras objetivo; revisar tiempos y respuestas del lector.",
                    SivevOrigen.Humos);

            if (dto.Lecturas.Count == 0 || (soportaRpm && rpmValidas == 0))
                SivevLogger.Warning("Humos. No hay evidencia suficiente de lectura; revisar antes de calificar.", SivevOrigen.Humos);

            progreso?.Report(resumen);
        }

        #endregion

        #region Utilidades / ciclo de vida

        private static T Consultar<T>(Func<T> lectura, CancellationToken ct) {
            ct.ThrowIfCancellationRequested();
            T valor = lectura();
            ct.ThrowIfCancellationRequested();
            return valor;
        }

        private async Task<T> EjecutarAsync<T>(Func<T> accion, CancellationToken ct) {
            if (Volatile.Read(ref _disposed) != 0)
                throw new ObjectDisposedException(nameof(Humos));

            if (!await _operacion.WaitAsync(0, ct).ConfigureAwait(false))
                throw new InvalidOperationException("El lector SBD ya está ejecutando otra operación.");

            try {
                if (Volatile.Read(ref _disposed) != 0)
                    throw new ObjectDisposedException(nameof(Humos));

                // Elm327 usa operaciones seriales síncronas. Ejecutarlas fuera de WinForms.
                // La cancelación se comprueba entre comandos, sin cerrar un COM en uso.
                return await Task.Run(accion).ConfigureAwait(false);

            } finally {
                _operacion.Release();
            }
        }

        private void CerrarSesion() {
            var elm = _elm;
            _elm = null;
            _lectura = null;
            elm?.Dispose();
        }

        /// <summary>
        /// Si una operación está en curso, cancela su token desde el llamador y espera
        /// esta llamada. No cerrar el puerto concurrentemente con un comando.
        /// </summary>
        public async ValueTask DisposeAsync() {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
                return;

            await _operacion.WaitAsync().ConfigureAwait(false);

            try {
                CerrarSesion();
            } finally {
                _operacion.Release();
            }
        }

        #endregion
    }
}
