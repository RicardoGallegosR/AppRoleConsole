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
        // Distribuir el objetivo de muestras entre la lectura inicial y la de cierre.
        public const int MuestrasObjetivo = DuracionSegundos * 1000 / IntervaloMuestreoMs;

        public sealed class MedicionIncompletaException : Exception {
            public MedicionIncompletaException(string motivo) : base(motivo) { }
        }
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

        /// <summary>Motivo para el operador cuando SpSetHumosAsync devuelve MuestreoCompleto = false.</summary>
        public string? MotivoIncompleta { get; private set; }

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
                    Consultar(() => { elm.Initialize(showHeaders: true); return true; }, ct);

                    LeerIdentificacionLector(elm, dto, progreso, ct);
                    LeerIdentificacionVehiculo(elm, dto, progreso, ct);

                    // Con encabezados, las RPM se toman de la ECU del motor aunque respondan varias.
                    // Dejar el formato listo para las lecturas posteriores de RPM.
                    string headers = Consultar(() => elm.ExecRaw("ATH1", 1500), ct);

                    if (!headers.Split(new[] { '\r', '\n', '>' }, StringSplitOptions.RemoveEmptyEntries).Any(s => s.Trim().Equals("OK", StringComparison.OrdinalIgnoreCase))) {
                        throw new InvalidOperationException("El lector no confirmó ATH1.");
                    }

                    if (dto.TieneSBD && !SoportaRpm(dto))
                        throw new MedicionIncompletaException("No se pudieron verificar las RPM. Revise el equipo de medición.");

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
        /// Ventana de al menos 30 segundos desde la primera lectura válida hasta la de cierre.
        /// No califica el resultado visual ni guarda en SQL.
        /// Si la medición se interrumpe devuelve MuestreoCompleto = false, sin lecturas, y MotivoIncompleta.
        /// </summary>
        public Task<LecturaHumosDto> SpSetHumosAsync(IProgress<string>? progreso = null, IProgress<int>? porcentaje = null, IProgress<short?>? rpmProgress = null, IProgress<decimal?>? batteryProgress = null, CancellationToken ct = default,
            IProgress<long>? inicioMuestreo = null, IProgress<int>? muestrasProgress = null) {
            return EjecutarAsync(() => {
                var elm = _elm ?? throw new InvalidOperationException("Primero ejecuta PrepararAsync.");
                var dto = _lectura ?? throw new InvalidOperationException("No hay una lectura de humos preparada.");

                MotivoIncompleta = null;
                try {
                    TomarLecturas(elm, dto, progreso, porcentaje, rpmProgress, batteryProgress,
                        ct, inicioMuestreo, muestrasProgress);
                    ct.ThrowIfCancellationRequested();
                    dto.MuestreoCompleto = true;
                    return dto;

                } catch (OperationCanceledException) {
                    SivevLogger.Warning("Humos. Muestreo cancelado; no se debe tratar como prueba completa.", SivevOrigen.Humos);
                    throw;

                } catch (MedicionIncompletaException ex) {
                    // Situación esperada: se informa al llamador para que el operador pueda reintentar.
                    SivevLogger.Warning($"Humos. Medición incompleta: {ex.Message}", SivevOrigen.Humos);
                    dto.MuestreoCompleto = false;
                    dto.Lecturas.Clear();
                    MotivoIncompleta = ex.Message;
                    return dto;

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

            dto.MuestreoCompleto = false;
            dto.Lecturas.Clear();
            if (!SoportaRpm(dto))
                throw new MedicionIncompletaException("No se pudieron verificar las RPM. Revise el equipo de medición.");

            porcentaje?.Report(0);
            muestrasProgress?.Report(0);
            var ventana = new VentanaRpm();
            long aceleracion = Stopwatch.GetTimestamp();
            const double intervaloMs = (double)DuracionSegundos * 1000 / (MuestrasObjetivo - 1);
            while (true) {
                ct.ThrowIfCancellationRequested();
                long ciclo = Stopwatch.GetTimestamp();
                decimal? rpm = Consultar(() => elm.ReadRpmDecimal(), ct);
                long marca = Stopwatch.GetTimestamp();
                DateTime fecha = DateTime.Now;
                rpmProgress?.Report((short?)rpm);

                // La cuenta regresiva indica cuándo acelerar, no acredita RPM.
                if (dto.Lecturas.Count == 0 && rpm.HasValue && rpm < RpmMinima &&
                    Stopwatch.GetElapsedTime(aceleracion, marca).TotalSeconds < 10) {
                    if (ct.WaitHandle.WaitOne(IntervaloMuestreoMs))
                        ct.ThrowIfCancellationRequested();
                    continue;
                }
                bool completa = ventana.Registrar(marca, rpm);
                if (dto.Lecturas.Count == 0)
                    inicioMuestreo?.Report(marca);

                // El TVP requiere voltaje en cada fila. No inventar valores ni omitir RPM en silencio.
                decimal? voltaje = Consultar(() => elm.ReadVoltageDecimal(), ct);
                batteryProgress?.Report(voltaje);
                if (voltaje is not (> 0m and <= 999.999m))
                    throw new MedicionIncompletaException("Medición incompleta. Revise la conexión del equipo.");

                dto.Lecturas.Add(new LecturaSbdDto {
                    Fecha = fecha,
                    RPM = (short?)rpm,
                    voltaje = decimal.Round(voltaje.Value, 3)
                });
                muestrasProgress?.Report(dto.Lecturas.Count);
                if (completa)
                    break;

                porcentaje?.Report((int)(ventana.Transcurrido.TotalSeconds * 100 / DuracionSegundos));
                // El último intervalo también debe terminar con una lectura real.
                int espera = (int)Math.Ceiling(intervaloMs - Stopwatch.GetElapsedTime(ciclo).TotalMilliseconds);
                if (espera > 0 && ct.WaitHandle.WaitOne(espera))
                    ct.ThrowIfCancellationRequested();
            }
            ct.ThrowIfCancellationRequested();
            porcentaje?.Report(100);
            string resumen = $"Humos. {dto.Lecturas.Count} muestras en rango durante {ventana.Transcurrido.TotalSeconds:F2} s.";
            SivevLogger.Information(resumen, SivevOrigen.Humos);
            progreso?.Report(resumen);
        }

        internal sealed class VentanaRpm {
            private long? inicio;
            private long anterior;
            public TimeSpan Transcurrido { get; private set; }

            public bool Registrar(long marca, decimal? rpm) {
                if (!rpm.HasValue)
                    throw new MedicionIncompletaException("Se perdió la lectura de RPM. Revise la conexión.");
                if (rpm < RpmMinima || rpm > RpmMaxima)
                    throw new MedicionIncompletaException($"Mantenga entre {RpmMinima:N0} y {RpmMaxima:N0} RPM durante toda la prueba.");

                // Tolerancia técnica: hasta dos intervalos de muestreo entre lecturas consecutivas.
                if (inicio.HasValue && (marca <= anterior || Stopwatch.GetElapsedTime(anterior, marca).TotalMilliseconds > 2 * IntervaloMuestreoMs)) {
                    throw new MedicionIncompletaException("Se interrumpió la medición de RPM. Revise la conexión.");
                }

                inicio ??= marca;
                anterior = marca;
                Transcurrido = Stopwatch.GetElapsedTime(inicio.Value, marca);
                return Transcurrido.TotalSeconds >= DuracionSegundos;
            }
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
