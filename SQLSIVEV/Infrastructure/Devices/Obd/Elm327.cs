using SQLSIVEV.Infrastructure.Utils;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO.Ports;
using System.Linq;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace SQLSIVEV.Infrastructure.Devices.Obd {
    public class ReadinessFrame {
        /// Trama completa encontrada.
        /// Ejemplo: 41010007E100
        public string Raw { get; init; } = string.Empty;

        /// Byte A
        /// MIL + cantidad DTC
        public byte A { get; init; }

        /// Byte B
        /// Monitores continuos + tipo ignición
        public byte B { get; init; }

        /// Byte C
        /// Monitores no continuos soportados
        public byte C { get; init; }

        /// Byte D
        /// Monitores no continuos completos
        public byte D { get; init; }

        /// true = diésel
        /// false = gasolina
        public bool CompressionIgnition =>
            (B & 0x08) != 0;

        /// Cantidad de monitores continuos soportados
        public int ContinuousSupportedCount =>
            CountBits(B & 0x07);

        /// Cantidad de monitores no continuos soportados
        public int NonContinuousSupportedCount =>
            CountBits(C);

        /// Score total de calidad readiness
        public int ReadinessScore {
            get {
                int score = 0;

                score += ContinuousSupportedCount;
                score += NonContinuousSupportedCount * 2;
                if (C == 0)
                    score -= 5;

                return score;
            }
        }
        public bool HasUsefulReadiness =>
            ReadinessScore > 0;

        private static int CountBits(int value) {
            int count = 0;

            while (value != 0) {
                count += value & 1;
                value >>= 1;
            }

            return count;
        }

        public override string ToString() {
            return $"{Raw} | Score={ReadinessScore}";
        }
    }
    public sealed partial class Elm327 : IDisposable {
        private readonly SerialPort _port;
        private readonly IObdLogger? _logger;
        private bool? _can;
        // Dígito de ATDPN sin el prefijo A. null = protocolo no confirmado.
        private string? _protocoloObd;
        #region Configuracion del Logger 
        public interface IObdLogger {
            void Info(string mensaje);
            void RawTx(string comando);
            void RawRx(string respuesta);
            void Error(string mensaje, Exception? ex = null);
        }
        #endregion
        public Elm327(string portName, int baud = 38400, int readTimeoutMs = 10_000, int writeTimeoutMs = 2_000, IObdLogger? logger = null) {
            var p = portName;
            _logger = logger;
            _port = new SerialPort(p, baud) {
                Parity = Parity.None,
                DataBits = 8,
                StopBits = StopBits.One,
                Handshake = Handshake.None,
                ReadTimeout = readTimeoutMs,
                WriteTimeout = writeTimeoutMs,
                NewLine = "\r",
                Encoding = Encoding.ASCII,
                //DtrEnable = true,
                DtrEnable = false,
                //RtsEnable = true
                RtsEnable = false,
            };
        }
        public string? ReadAdapterElmVersion(int timeoutMs = 3000)
            => ReadAdapterText("ATI", timeoutMs);

        // STI: firmware STN real si está disponible; ATI para los ELM.
        public string? ReadAdapterFirmware(int timeoutMs = 3000, bool tryStn = true) {
            if (tryStn) {
                string? stn = ReadAdapterText("STI", timeoutMs);
                if (stn != null && Regex.IsMatch(stn, @"^STN\s*\d+\b",
                                                       RegexOptions.IgnoreCase))
                    return stn;
            }

            return ReadAdapterElmVersion(timeoutMs);
        }

        // AT@1: descripción que declara el adaptador.
        // Puede ser genérica ("OBDII to RS232 Interpreter").
        public string? ReadAdapterDescription(int timeoutMs = 3000)
            => ReadAdapterText("AT@1", timeoutMs);

        // AT@2: identificador programado, NO necesariamente número de serie.
        public string? ReadAdapterIdentifier(int timeoutMs = 3000)
            => ReadAdapterText("AT@2", timeoutMs);

        // STDI: identificación de hardware, en adaptadores STN compatibles.
        public string? ReadAdapterHardwareId(int timeoutMs = 3000)
            => ReadAdapterText("STDI", timeoutMs);

        // STSN: serie de fábrica de adaptadores STN/OBDLink compatibles.
        // En ELM genérico o con respuesta inválida se devuelve null.
        public string? ReadAdapterSerialNumber(int timeoutMs = 3000) {
            string? serial = ReadAdapterText("STSN", timeoutMs);

            return serial != null && Regex.IsMatch(serial, @"^[0-9]{12}$")
                ? serial
                : null;
        }

        // ATDPN: consulta el código hexadecimal del protocolo.
        // A6 => automático, protocolo 6; AA => automático, protocolo 10.
        // A (un solo carácter) => protocolo 10 seleccionado manualmente.
        // 0 / A0 no representan un protocolo determinado.
        // Consultar después de recibir una respuesta válida a 0100.
        public (string CodigoRaw, byte? Codigo, bool Automatico)? ReadProtocolInfo(
            int timeoutMs = 3000) {

            foreach (string line in ResponseLines(ExecRaw("ATDPN", timeoutMs), "ATDPN")) {
                string raw = Regex.Replace(line, @"\s+", "").ToUpperInvariant();

                if (!Regex.IsMatch(raw, @"^(?:A)?[0-9A-C]$"))
                    continue;

                bool automatico = raw.Length == 2;
                byte codigo = Convert.ToByte(raw[raw.Length - 1].ToString(), 16);

                return (raw, codigo == 0 ? (byte?)null : codigo, automatico);
            }

            return null;
        }
        public byte[]? ReadSupportedPidsMask(string cmd, int timeoutMs = 3000) {
            if (cmd == null || !Regex.IsMatch(cmd, @"^(?:01|09)[0-9A-Fa-f]{2}$") ||
                Convert.ToInt32(cmd.Substring(2), 16) % 0x20 != 0)
                throw new ArgumentException("Se requiere un bloque de PIDs soportados de modo 01 o 09.", nameof(cmd));

            var abcd = ReadPidABCD(cmd, timeoutMs);
            if (!abcd.HasValue)
                return null;

            return new byte[] {
                (byte)abcd.Value.A, (byte)abcd.Value.B,
                (byte)abcd.Value.C, (byte)abcd.Value.D
            };
        }
        public static string[] GetPorts() => SerialPort.GetPortNames()
            .OrderBy(s => s, StringComparer.OrdinalIgnoreCase).ToArray();

        public void Open() {
            if (!_port.IsOpen) _port.Open();
            SafeDrain();
        }

        public void Dispose() {
            try { if (_port.IsOpen) _port.Close(); } catch { }
        }

        // ====== Núcleo de lectura no bloqueante por línea ======
        private string ReadUntilPrompt(int timeoutMs) {
            var sw = Stopwatch.StartNew();
            var sb = new StringBuilder();

            while (sw.ElapsedMilliseconds < timeoutMs) {
                try {
                    var chunk = _port.ReadExisting();
                    if (!string.IsNullOrEmpty(chunk)) {
                        sb.Append(chunk);
                        if (sb.ToString().Contains(">"))
                            break;
                    } else {
                        Thread.Sleep(20);
                    }
                } catch (TimeoutException) {
                    // seguimos intentando hasta agotar timeoutMs
                }
            }
            return sb.ToString();
        }

        private static string Clean(string s) {
            return s.Replace("\r", "\n")
                    .Replace("\0", "")
                    .Trim();
        }

        private void SafeDrain() {
            try { _port.DiscardInBuffer(); _port.DiscardOutBuffer(); } catch { }
        }

        // Despierta el ELM: CR, AT, busca OK o '>'
        public bool Probe(int timeoutMs = 1500) {
            _port.Write("\r");                   // wake
            Thread.Sleep(100);
            SafeDrain();

            _port.Write("AT\r");
            var resp = ReadUntilPrompt(timeoutMs);
            resp = Clean(resp);
            return resp.IndexOf("OK", StringComparison.OrdinalIgnoreCase) >= 0
                   || resp.Contains(">");
        }

        /* 17/04/2026 Se realiza el cambio para limpiar los buffer antes de cada lectura, 
         * y así evitar que queden datos viejos que puedan confundir la lectura. 
         * Además, se ajusta el método ExecRaw para que sea más robusto ante respuestas lentas o con basura.
        public string ExecRaw(string cmd, int timeoutMs = 1500) {
            _port.Write(cmd + "\r");
            var resp = ReadUntilPrompt(timeoutMs);
            return Clean(resp);
        }
        */

        /*
         Cambio generado tras la observación del MH01
         */
        public string ExecRaw(string cmd, int timeoutMs = 1500) => EjecutarComando(cmd, timeoutMs, !cmd.StartsWith("AT", StringComparison.OrdinalIgnoreCase) && !cmd.StartsWith("ST", StringComparison.OrdinalIgnoreCase));

#if DEBUG
        // Solo para el emulador. Conservar únicamente las dos respuestas de diagnóstico.
        internal string Respuesta0101 { get; private set; } = "sin respuesta";
        internal string Respuesta03 { get; private set; } = "sin respuesta";
#endif
        // SAE J1979 §6.2.4.2 e), §6.2.4.3 y Tabla 11: 7F xx 78 significa "respuesta en proceso",
        // no un rechazo. 7F 01 21 se admite hasta cinco veces durante la inicialización.
        private const int EsperaFinalMs = 30_000;
        private const int MaxReintentosOcupada = 5;

        private string EjecutarComando(string cmd, int timeoutMs, bool exigirFin) {
            string respuesta = EnviarYLeer(cmd, timeoutMs, exigirFin);
            if (!exigirFin || cmd.StartsWith("AT", StringComparison.OrdinalIgnoreCase))
                return respuesta;

            var espera = ClasificarEspera(respuesta, cmd);
            for (int i = 0; espera == Espera.Ocupada && i < MaxReintentosOcupada; i++) {
                Thread.Sleep(200);
                respuesta = EnviarYLeer(cmd, timeoutMs, exigirFin);
                espera = ClasificarEspera(respuesta, cmd);
            }
            if (espera != Espera.Pendiente)
                return respuesta;

            // SUPUESTO (falta comprobar con el lector real): al vencer su temporizador, el ELM327 muestra
            // '>' y deja de escuchar. Se fija su espera máxima (FF x 4 ms, cerca de 1 s) y se repite la
            // consulta hasta tener la respuesta final de cada ECU que pidió tiempo.
            var reloj = Stopwatch.StartNew();
            EnviarYLeer("ATAT0", 1500, false);
            EnviarYLeer("ATSTFF", 1500, false);
            try {
                while (espera != Espera.Ninguna && reloj.ElapsedMilliseconds < EsperaFinalMs) {
                    respuesta = EnviarYLeer(cmd, Math.Max(timeoutMs, 10_000), exigirFin);
                    // Una ECU ocupada puede no contestar la repetición: seguir hasta agotar el plazo.
                    espera = respuesta.Contains("NO DATA", StringComparison.OrdinalIgnoreCase)
                        ? Espera.Pendiente : ClasificarEspera(respuesta, cmd);
                }
            } finally {
                EnviarYLeer("ATST00", 1500, false);   // 00 restablece el valor predeterminado
                EnviarYLeer("ATAT1", 1500, false);
            }
            return respuesta;
        }

        internal enum Espera { Ninguna, Ocupada, Pendiente }

        internal static Espera ClasificarEspera(string respuesta, string comando) {
            try {
                var mensajes = LeerMensajes(respuesta, comando.ToUpperInvariant());
                if (mensajes.Any(m => m.Nrc == 0x78)) return Espera.Pendiente;
                if (mensajes.Any(m => m.Nrc == 0x21)) return Espera.Ocupada;
            } catch (InvalidDataException) {
                // El método que solicitó el dato informa el error de formato.
            }
            return Espera.Ninguna;
        }

        private string EnviarYLeer(string cmd, int timeoutMs, bool exigirFin) {
            SafeDrain();                 // limpia basura previa
            _logger?.RawTx(cmd);
            _port.Write(cmd + "\r");
            var resp = ReadUntilPrompt(timeoutMs);
#if DEBUG
            if (cmd == "0101" || cmd == "03") {
                string trama = resp.Length > 256 ? resp.Substring(0, 256) + "…" : resp;
                trama = trama.Replace("\r", " ").Replace("\n", " ").Trim();
                if (cmd == "0101") Respuesta0101 = trama;
                else Respuesta03 = trama;
            }
#endif
            _logger?.RawRx(resp);
            if (exigirFin && !resp.Contains('>'))
                throw new TimeoutException($"Respuesta incompleta para {cmd}.");
            if (exigirFin && !string.IsNullOrWhiteSpace(resp[(resp.IndexOf('>') + 1)..]))
                throw new InvalidDataException($"Fin de respuesta ambiguo para {cmd}.");
            var clean = Clean(resp);
            SafeDrain();                 // opcional: deja limpio para el siguiente
            return clean;
        }

        // Los encabezados identifican a la ECU de cada trama (SAE J1979 §6.2.1 y Tabla 17).
        public void Initialize(bool showHeaders = true) {
            _can = null;
            _protocoloObd = null;
            _uds = false;
            // 1) Wake / probe un poco más paciente
            if (!Probe(2500)) { _port.Write("\r\r"); ReadUntilPrompt(1000); }

            // 2) Reset: dale tiempo real, y drena después
            _port.Write("ATZ\r");
            ReadUntilPrompt(6000);     // reset puede tardar
            SafeDrain();

            // 3) Config base (timeouts más razonables)
            ExecRaw("ATE0", 1500);
            ExecRaw("ATL0", 1500);
            ExecRaw("ATS0", 1500);
            ExecRaw(showHeaders ? "ATH1" : "ATH0", 1500);

            // 4) Ajustes que ayudan a clones/ECUs lentas
            ExecRaw("ATCAF1", 1500);   // auto-format
            ExecRaw("ATAT1", 1500);    // adaptive timing

            // 5) Auto-protocolo: 4.5s está bien
            ExecRaw("ATSP0", 4500);

            // 6) El ANCLA: enganchar protocolo (aquí estaba tu cuello)
            bool responde0100;
            try {
                responde0100 = Contiene4100(ExecRaw("0100", 10_000));

                // (opcional pero MUY recomendable) validar 41 00
                // si no hay 4100, repetir 1 vez con settle
                if (!responde0100) {
                    Thread.Sleep(200);
                    responde0100 = Contiene4100(ExecRaw("0100", 10_000));
                }
            } catch (TimeoutException) {
                // La búsqueda automática puede agotar el tiempo si el vehículo solo habla J1979-2.
                CancelarComando();
                if (!DetectarUds())
                    throw;
                responde0100 = true;
            }

            // SAE J1979-2 Figura 4: 0100 sin respuesta positiva -> probar OBDonUDS.
            if (!responde0100)
                DetectarUds();

            SafeDrain();
        }

        public string WaitAndGetProtocolText(int maxTries = 4, int settleMs = 150) {
            string proto = "";

            if (_uds) {
                // Protocolo ya fijado por DetectarUds; estos vehículos no contestan 0100.
                _can = true;
                return ReadProtocolText();
            }

            _can = null;
            _protocoloObd = null;
            for (int i = 0; i < maxTries; i++) {
                var r0100 = ExecRaw("0100", 10_000); // negociación
                Thread.Sleep(settleMs);

                // Validar que hubo respuesta real a 0100
                var compact = r0100.Replace(" ", "").Replace("\r", "").Replace("\n", "");
                bool ok0100 = compact.Contains("4100", StringComparison.OrdinalIgnoreCase);

                if (!ok0100) {
                    // si no hubo 4100, reintenta sin confiar en ATDP
                    continue;
                }

                // Leer protocolo con más paciencia (porque 1500 puede ser corto)
                var dp  = ExecRaw("ATDP", 3000).Replace("\n", " ").Trim();
                var dpn = ExecRaw("ATDPN", 3000).Trim();
                proto = string.IsNullOrWhiteSpace(dpn) ? dp : $"{dp} ({dpn})";
                string protocolo = dpn.TrimEnd('>', ' ', '\n', '\r').ToUpperInvariant();
                if (protocolo.Length == 2 && protocolo[0] == 'A')
                    protocolo = protocolo[1..];
                _protocoloObd = protocolo;
                _can = protocolo switch {
                    "6" or "7" or "8" or "9" => true,
                    "1" or "2" or "3" or "4" or "5" => false,
                    _ => null
                };

                // A0 = no negociado / no determinado
                if (!proto.Contains("(A0", StringComparison.OrdinalIgnoreCase))
                    break;
            }

            //SivevLogger.Information($"Lectura PID 0100 valor {proto}");
            return proto;
        }
        public short? ReadRpmShort() => (short?)ReadRpmDecimal();

        internal decimal? ReadRpmDecimal() => InterpretarRpm(EjecutarComando(ComandoPid("010C"), 5000, true), ComandoPid("010C"));

        internal static decimal? InterpretarRpm(string respuesta, string comando = "010C") {

            try {
                var datos = InterpretarPid(respuesta, comando, 2);
                return datos == null ? null : (datos[0] * 256 + datos[1]) / 4m;
            } catch (InvalidDataException) {
                return null;
            }
        }

        public int? ReadRpm()
            => (int?)ReadRpmDecimal();

        public uint? ReadOdometer01A6(int timeoutMs = 5000) {
            var datos = ReadPidABCD("01A6", timeoutMs);
            if (datos == null) return null;
            var (a, b, c, d) = datos.Value;
            return ((uint)a << 24) | ((uint)b << 16) | ((uint)c << 8) | (uint)d;
        }



        public short? ReadSpeedKmh()
            => (short?)ReadPidA("010D");

        // SAE J1979 §§7.9 y 8.9. En CAN el primer byte cuenta registros completos.
        // En ISO/KWP/J1850 cada respuesta lleva índice y cuatro bytes de información.
        // Cada ECU numera sus propias respuestas desde 1, por lo que se arman por separado.
        internal static List<byte[]> InterpretarInfo09(string respuesta, string cmd, int ancho)
            => InterpretarInfo09PorEcu(respuesta, cmd, ancho).Select(r => r.Datos).ToList();

        internal static List<(string Origen, byte[] Datos)> InterpretarInfo09PorEcu(string respuesta, string cmd, int ancho) {
            var registros = new List<(string Origen, byte[] Datos)>();
            // La ECU del motor va primero y el orden es estable: CAL ID y CVN salen en el mismo orden de ECU.
            var grupos = ExigirPositivas(LeerMensajes(respuesta, cmd), cmd).GroupBy(m => m.Origen)
                .OrderBy(g => EsEcuMotor(g.Key) ? 0 : 1).ThenBy(g => g.Key, StringComparer.Ordinal);
            foreach (var grupo in grupos) {
                var fragmentos = new List<byte>();
                int fila = 1;
                foreach (var (_, mensaje, _) in grupo) {
                    if (!mensaje.StartsWith("49" + cmd[2..]) || mensaje.Length < 8)
                        throw new InvalidDataException($"Respuesta de identificación inválida para {cmd}.");
                    int cantidad = Convert.ToByte(mensaje.Substring(4, 2), 16);
                    var datos = Convert.FromHexString(mensaje[6..]);
                    // Con cuatro bytes puede ser un índice (fuera de CAN) o un único CVN de CAN.
                    // Ambos casos dan el mismo registro cuando el índice es 1.
                    if (datos.Length != 4 && cantidad != 0 && datos.Length == cantidad * ancho && fragmentos.Count == 0) {
                        for (int i = 0; i < datos.Length; i += ancho)
                            registros.Add((grupo.Key, datos[i..(i + ancho)]));
                        continue;
                    }
                    // Sin encabezado, otra ECU puede volver a empezar en 1 al terminar la anterior.
                    if (cantidad == 1 && fragmentos.Count == 0 && grupo.Key.Length == 0)
                        fila = 1;
                    if (datos.Length != 4 || cantidad != fila++)
                        throw new InvalidDataException($"Longitud o secuencia incorrecta en {cmd}.");
                    fragmentos.AddRange(datos);
                    if (cmd == "0902" && cantidad == 1) {
                        if (fragmentos.Take(3).Any(b => b != 0))
                            throw new InvalidDataException("Relleno de VIN inválido.");
                        fragmentos.RemoveRange(0, 3);
                    }
                    if (fragmentos.Count == ancho) {
                        registros.Add((grupo.Key, fragmentos.ToArray()));
                        fragmentos.Clear();
                    }
                }
                if (fragmentos.Count != 0)
                    throw new InvalidDataException($"Registro incompleto en {cmd}.");
            }
            return registros;
        }

        private List<byte[]> LeerInfo09(string cmd, int ancho, int timeoutMs) {
            try {
                if (_uds) {
                    string did = "22F8" + cmd[2..];
                    return InterpretarInfo22(ConsultarUds(did, timeoutMs), did, ancho);
                }
                return InterpretarInfo09(ExecRaw(cmd, timeoutMs), cmd, ancho);
            } catch (Exception ex) when (ex is InvalidDataException or TimeoutException) {
                _logger?.Error($"InfoType {cmd}: {ex.Message}");
                return new List<byte[]>();
            }
        }

        public string? ReadVin() {
            // Un módulo sin programar puede contestar con '?' (SAE J1979 §7.9.1): solo cuentan los VIN válidos.
            // Dos VIN válidos distintos siguen siendo un conflicto y no se elige uno en silencio.
            var vins = LeerInfo09("0902", 17, 10000)
                .Select(bytes => Encoding.ASCII.GetString(bytes))
                .Where(vin => Regex.IsMatch(vin, "^[A-HJ-NPR-Z0-9]{17}$")).Distinct().ToArray();
            if (vins.Length > 1)
                _logger?.Error("InfoType 0902: las ECU reportan VIN distintos.");
            return vins.Length == 1 ? vins[0] : null;
        }

        public List<string> ReadCvns() => LeerCvns(null, 10000);

        private List<string> LeerCvns(int? esperados, int timeout) {
            var valores = LeerInfo09("0906", 4, timeout);
            // 0905 cuenta mensajes, no CVN (SAE J1979 §7.9.3.3, p. 83). En CAN un solo mensaje puede traer
            // varios CVN y la cantidad válida es la que declara 0906 (§8.9.3.3, p. 132), que ya se comprobó
            // contra la longitud recibida. Recibir más de lo anunciado no es una lectura incompleta.
            if (esperados > 0 && valores.Count < esperados)
                throw new InvalidDataException($"0906: se esperaban {esperados} CVN y llegaron {valores.Count}.");
            if (esperados > 0 && valores.Count > esperados) {
                string aviso = $"0905 anunció {esperados} y 0906 entregó {valores.Count} CVN completos. Se conservan todos.";
                _logger?.Info(aviso);
                SivevLogger.Information(aviso, SivevOrigen.Scanner);
            }
            return valores.Select(v => Convert.ToHexString(v)).ToList();
        }


        public double? ReadVoltage() {
            var resp = ExecRaw("ATRV", 2000).Replace(" ", "").Replace("\n", "").Replace("\r", "");
            var m = Regex.Match(resp, @"(\d+(?:\.\d+)?)V", RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            if (double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var v))
                return v;
            return null;
        }
        public decimal? ReadVoltageDecimal() {
            var resp = EjecutarComando("ATRV", 2000, true).Replace(" ", "").Replace("\n", "").Replace("\r", "");
            var m = Regex.Match(resp, @"^(?:ATRV)?(\d+(?:\.\d+)?)V>?$", RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            if (double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var v))
                return (decimal)v;
            return null;
        }

        // PIDs escalares: se usa la ECU del motor. Si no respondió, se acepta un valor único o repetido;
        // dos valores diferentes sin ECU del motor identificada son ambiguos.
        // En las máscaras, un bit encendido en cualquier ECU permite consultar ese PID.
        internal static byte[]? InterpretarPid(string respuesta, string comando, int longitud) {
            if (!Regex.IsMatch(comando, @"^(01|09|22[fF][48])[0-9a-fA-F]{2}$") || longitud <= 0)
                throw new ArgumentException("Se requiere un PID de modo 01 o 09 y su longitud.");
            comando = comando.ToUpperInvariant();
            string prefijo = (comando[..2] switch { "09" => "49", "22" => "62", _ => "41" }) + comando[2..];
            bool mascara = Convert.ToInt32(comando[^2..], 16) % 32 == 0 && longitud == 4;
            var mensajes = LeerMensajes(respuesta, comando);
            var elegidos = mensajes.Where(m => m.Nrc == null).ToList();
            if (elegidos.Count == 0)
                ExigirPositivas(mensajes, comando);
            if (!mascara) {
                string? motor = elegidos.Select(m => m.Origen).Where(EsEcuMotor)
                    .OrderBy(o => o, StringComparer.Ordinal).FirstOrDefault();
                if (motor != null)
                    elegidos = elegidos.Where(m => m.Origen == motor).ToList();
            }
            byte[]? datos = null;
            foreach (var elegido in elegidos) {
                string mensaje = elegido.Datos;
                // §7.9.2.2, Tabla 91: fuera de CAN, la máscara del servicio 09 lleva MessageCount.
                if (mascara && prefijo.StartsWith("49") && mensaje.Length == 14 && mensaje.StartsWith(prefijo + "01"))
                    mensaje = prefijo + mensaje[6..];
                if (!mensaje.StartsWith(prefijo) || mensaje.Length != prefijo.Length + longitud * 2)
                    throw new InvalidDataException($"Respuesta o longitud incorrecta para {comando}.");
                byte[] bytes = Convert.FromHexString(mensaje[prefijo.Length..]);
                if (datos == null) {
                    datos = bytes;
                } else if (mascara) {
                    for (int i = 0; i < datos.Length; i++)
                        datos[i] |= bytes[i];
                } else if (!datos.SequenceEqual(bytes)) {
                    throw new InvalidDataException($"Las ECU discrepan en {comando}.");
                }
            }
            return datos;
        }

        // Los InfoType impares informan cuántos mensajes enviará cada ECU (§7.9.3.3): el total es la suma.
        internal static int? SumarConteo09(string respuesta, string comando) {
            var mensajes = ExigirPositivas(LeerMensajes(respuesta, comando), comando);
            if (mensajes.Count == 0)
                return null;
            if (mensajes.Any(m => !m.Datos.StartsWith("49" + comando[2..]) || m.Datos.Length != 6))
                throw new InvalidDataException($"Respuesta o longitud incorrecta para {comando}.");
            return mensajes.Sum(m => Convert.ToInt32(m.Datos.Substring(4, 2), 16));
        }

        private int? LeerConteo09(string cmd, int timeoutMs) {
            if (_uds)
                return null;    // J1979-2 no usa contadores de mensajes (§8.9.2.4, p. 70)
            try {
                return SumarConteo09(ExecRaw(cmd, timeoutMs), cmd);
            } catch (Exception ex) when (ex is InvalidDataException or TimeoutException) {
                _logger?.Error($"InfoType {cmd}: {ex.Message}");
                return null;
            }
        }

        private byte[]? ConsultarPid(string cmd, int timeoutMs, int longitud) {
            cmd = ComandoPid(cmd);
            try {
                return InterpretarPid(ExecRaw(cmd, timeoutMs), cmd, longitud);
            } catch (InvalidDataException ex) {
                _logger?.Error($"PID {cmd}: {ex.Message}");
                return null;
            } catch (TimeoutException ex) {
                _logger?.Error($"PID {cmd}: {ex.Message}");
                return null;
            }
        }

        private (int A, int B)? ReadPidAB(string cmd, int timeoutMs = 3000) {
            var datos = ConsultarPid(cmd, timeoutMs, 2);
            return datos == null ? null : (datos[0], datos[1]);
        }

        private int? ReadPidA(string cmd, int timeoutMs = 3000)
            => ConsultarPid(cmd, timeoutMs, 1)?[0];
        public string ReadProtocolText() {
            var dp = ExecRaw("ATDP", 1500).Replace("\n", " ").Trim();
            var dpn = ExecRaw("ATDPN", 1500).Trim();
            return string.IsNullOrWhiteSpace(dpn) ? dp : $"{dp} ({dpn})";
        }

        // Distancia con MIL encendido (PID 01 21) en km
        public int? ReadDistanceWithMilKm() {
            var ab = ReadPidAB("0121", 3000);
            //SivevLogger.Information($"PID 0121 Valor ab.HasValue: {ab.HasValue} km");
            return ab.HasValue ? (int?)(ab.Value.A * 256 + ab.Value.B) : null;
        }

        // Distancia desde que se borraron DTC (PID 01 31) en km
        public int? ReadDistanceSinceClearKm() {
            var ab = ReadPidAB("0131", 3000);
            //SivevLogger.Information($"PID 0131 Valor ab.HasValue: {ab.HasValue} km");
            return ab.HasValue ? (int?)(ab.Value.A * 256 + ab.Value.B) : null;
        }

        // Tiempo con MIL encendido (PID 01 4D) en minutos
        public int? ReadRunTimeMilMinutes() {
            var ab = ReadPidAB("014D", 3000);
            //SivevLogger.Information($"PID 014D Valor ab.HasValue: {ab.HasValue} minutos");
            return ab.HasValue ? (int?)(ab.Value.A * 256 + ab.Value.B) : null;
        }

        // Tiempo desde que se borraron DTC (PID 01 4E) en minutos
        public int? ReadTimeSinceDtcClearedMinutes() {
            var ab = ReadPidAB("014E", 3000);
            //SivevLogger.Information($"PID 014E Valor ab.HasValue: {ab.HasValue} minutos");
            return ab.HasValue ? (int?)(ab.Value.A * 256 + ab.Value.B) : null;
        }



        // Solicitados por Toñin Cara de pan :D
        public int? TiempoTotalSegundosOperacionMotor() {
            var ab = ReadPidAB("011F", 5_000);
            //SivevLogger.Information($"PID 011F Valor ab.HasValue: {ab.HasValue} segundos");
            return ab.HasValue ? (int?)(ab.Value.A * 256 + ab.Value.B) : null;
        }

        //LoadCalc.- Carga calculada del motor Load(%) = A*100/255
        public double? LoadCalc() {
            var valor = ReadPidA("0104", 3000);
            if (!valor.HasValue) return null;
            int A = valor.Value;
            double load = (A * 100.0) / 255.0;
            //SivevLogger.Information($"PID 0104 Carga calculada del motor: {load} %");
            return load;

            // O si lo quieres entero:
            // return Math.Round(load, 1);
        }

        // PID 011C - OBD requirements to which vehicle is designed
        //public string? NormaObd { get; init; }



        public byte? LeerNormativaObdVehiculo() {
            if (_uds)
                return (byte?)ReadPidA("011C", 9000);
            string respuesta = ExecRaw("011C", 9000);
            if (Regex.IsMatch(respuesta, @"^\s*(?:011C\s*)?NO\s*DATA\s*>?\s*$", RegexOptions.IgnoreCase))
                return null;
            return InterpretarPid(respuesta, "011C", 1)?[0];
        }
        private byte? ReadPidByteA(string cmd, int timeoutMs = 3000)
            => (byte?)ReadPidA(cmd, timeoutMs);
        /*
         Actualizacion 25/05/2026
        Al analizar las tramas se observo que estos PIDs (0105, 0106, 0107)
        solo contenían datos en el byte A, mientras que el byte B venía con valor null.
        
        Se analizaran individualmente para cada PID, y se ajustará la lectura para solo considerar el byte A
         */
        /*
        // PID 0105 - Temperatura del refrigerante (°C)
        // public int? CoolantTempC { get; init; }
        public short? TemperaturaRefrigeranteC() {
            var ab = ReadPidAB("0105", 5_000);
            if (!ab.HasValue)
                return null;

            int A = ab.Value.A;   // A es int, no byte

            int tempC = A - 40;
            return (short)tempC;
        }

        // PID 0106 - Short Term Fuel Trim Bank 1 (STFT B1)
        // public double? StftB1 { get; init; }
        public double? StftBank1() {
            var ab = ReadPidAB("0106", 4000);
            if (!ab.HasValue)
                return null;

            int A = ab.Value.A; // A es int

            double stft = (A - 128) * 100.0 / 128.0;

            // Si quieres redondear a 1 decimal:
            // stft = Math.Round(stft, 1);

            return stft;
        }



        // PID 0107 - Long Term Fuel Trim Bank 1 (LTFT B1)
        // public double? LtftB1 { get; init; }
        public double? LtftBank1() {
            var ab = ReadPidAB("0107", 4000);
            if (!ab.HasValue)
                return null;

            int A = ab.Value.A;  // A es int

            double ltft = (A - 128) * 100.0 / 128.0;

            // Si quieres dejarlo bonito:
            // ltft = Math.Round(ltft, 1);

            return ltft;
        }
        */
        // PID 0105 - Temperatura del refrigerante (°C)
        public short? TemperaturaRefrigeranteC() {
            var A = ReadPidA("0105", 5000);
            if (!A.HasValue)
                return null;
            int tempC = A.Value - 40;
            return (short)tempC;
        }

        // PID 0106 - Short Term Fuel Trim Bank 1 (STFT B1)
        public double? StftBank1() {
            var A = ReadPidA("0106", 4000);
            if (!A.HasValue)
                return null;
            double stft = (A.Value - 128) * 100.0 / 128.0;
            return Math.Round(stft, 2);
        }
        public decimal? StftBank1_decimal() {
            var A = ReadPidA("0106", 4000);
            if (!A.HasValue)
                return null;
            double stft = (A.Value - 128) * 100.0 / 128.0;
            return (decimal)Math.Round(stft, 2);
        }
        // PID 0107 - Long Term Fuel Trim Bank 1 (LTFT B1)
        public double? LtftBank1() {
            var A = ReadPidA("0107", 4000);
            if (!A.HasValue)
                return null;
            double ltft = (A.Value - 128) * 100.0 / 128.0;
            return Math.Round(ltft, 2);
        }
        public decimal? LtftBank1_decimal() {
            var A = ReadPidA("0107", 4000);
            if (!A.HasValue)
                return null;
            double ltft = (A.Value - 128) * 100.0 / 128.0;
            return (decimal)Math.Round(ltft, 2);
        }

        public short? TemperaturaAireAdmisionC() {
            var A = ReadPidA("010F", 3000);
            if (!A.HasValue) return null;

            int tempC = A.Value - 40;

            // Validación rápida por si viene basura
            if (tempC < -40 || tempC > 215) return null;

            return (short)tempC;
        }

        public decimal? FlujoAireMaf() {
            var ab = ReadPidAB("0110", 3000);
            if (!ab.HasValue)
                return null;

            int A = ab.Value.A;
            int B = ab.Value.B;

            // Fórmula: ((256 * A) + B) / 100  → resultado en gramos/segundo
            decimal maf = ((256 * A) + B) / 100.0m;
            return maf;
        }
        public decimal? FlujoAireMafKgPorHora() {
            var mafGs = FlujoAireMaf();
            if (!mafGs.HasValue)
                return null;

            // g/s → kg/h
            var mafKgH = mafGs.Value * 3.6m / 1000.0m;
            return mafKgH;
        }


        // PID 0111 - Throttle Position (TPS) en %
        // public double? Tps { get; init; }
        public decimal? PosicionAcelerador() {
            var valor = ReadPidA("0111", 5000);
            if (!valor.HasValue) return null;
            int A = valor.Value;


            decimal tps = (A * 100.0m) / 255.0m;

            // Si quieres, lo puedes redondear:
            // tps = Math.Round(tps, 1);

            return tps;
        }


        // PID 010E - Timing Advance (avance de encendido) en grados BTDC
        // public double? TimingAdvance { get; init; } Timing(° BTDC)=2/A​−64
        public double? AvanceEncendido() {
            var valor = ReadPidA("010E", 3000);
            if (!valor.HasValue) return null;
            int A = valor.Value;


            // Fórmula: (A / 2) - 64
            double timing = (A / 2.0) - 64.0;

            // Si quieres dejarlo más bonito:
            // timing = Math.Round(timing, 1);

            return timing;
        }

        public double? O2Sensor1Voltage() {
            var ab = ReadPidAB("0114", 3000);
            if (!ab.HasValue)
                return null;

            int A = ab.Value.A;

            // Fórmula: Voltaje = A / 200  (resultado en Volts)
            double voltage = A / 200.0;

            // Si quieres redondear:
            // voltage = Math.Round(voltage, 3);

            return voltage;
        }
        public double? O2Sensor2Voltage() {
            var ab = ReadPidAB("0115", 3000);
            if (!ab.HasValue)
                return null;

            int A = ab.Value.A;
            return A / 200.0;
        }


        // PID 012F - Nivel de combustible (%)
        // public double? FuelLevel { get; init; }
        public double? NivelCombustible() {
            var valor = ReadPidA("012F", 3000);
            if (!valor.HasValue) return null;
            int A = valor.Value;


            // Nivel en porcentaje (0–100%)
            double nivel = (A * 100.0) / 255.0;

            // Opcional: redondear a 1 decimal
            // nivel = Math.Round(nivel, 1);

            return nivel;
        }



        // PID 0133 - Presión barométrica en kPa  Presioˊn(kPa)=A
        //public int? BarometricPressure { get; init; }

        public short? PresionBarometrica() {
            var A = ReadPidA("0133", 4000);
            if (!A.HasValue) return null;
            return (short)A.Value; // kPa
        }


        // PID 0151 - Tipo de combustible
        //public string? FuelType { get; init; }

        public string? TipoCombustible() {
            var valor = ReadPidA("0151", 4000);
            if (!valor.HasValue) return null;
            int A = valor.Value;


            // Valores del ejemplo J1699-5 (VerifyPIDSupportAndData.c, szFUEL_TYPE); falta cotejar con SAE J1979-DA.
            // 23 no se traduce: ese mismo archivo indica que J1979 le dio dos significados.
            return A switch {
                0 => "No disponible",
                1 => "Gasolina",
                2 => "Metanol",
                3 => "Etanol",
                4 => "Diésel",
                5 => "Gas LP",
                6 => "Gas Natural Comprimido (CNG)",
                7 => "Propano",
                8 => "Eléctrico",
                9 => "Bicombustible (usando gasolina)",
                10 => "Bicombustible (usando metanol)",
                11 => "Bicombustible (usando etanol)",
                12 => "Bicombustible (usando gas LP)",
                13 => "Bicombustible (usando CNG)",
                14 => "Bicombustible (usando propano)",
                15 => "Bicombustible (usando batería)",
                16 => "Bicombustible (batería y combustión)",
                17 => "Híbrido Gasolina",
                18 => "Híbrido Etanol",
                19 => "Híbrido Diésel",
                20 => "Híbrido (usando batería)",
                21 => "Híbrido (batería y combustión)",
                22 => "Híbrido (en regeneración)",
                24 => "Bicombustible (usando gas natural)",
                25 => "Bicombustible (usando diésel)",
                26 => "Gas Natural (CNG o LNG)",
                27 => "Dual Diésel y CNG",
                28 => "Dual Diésel y LNG",
                29 => "Celda de combustible (hidrógeno)",
                30 => "Hidrógeno (combustión interna)",
                31 => "Queroseno",
                _ => $"Tipo desconocido (A = {A})"
            };
        }

        // public int? intFuelType { get; init; }

        public byte? byteTipoCombustible0151() {
            var valor = ReadPidA("0151", 3000);
            if (!valor.HasValue) return null;
            int A = valor.Value;


            return (byte)A;
        }
        // public int? intTipoCombustible0907 { get; init; }
        public byte? intTipoCombustible0907()
            => _uds ? null : ConsultarPid("0907", 9000, 1)?[0];



        public string? EcuAddress() {
            if (_uds)
                return LeerEcuAddressUds();
            return InterpretarEcuAddress(ExecRaw("090A", 3000));
        }

        // Conserva el valor que ya se guardaba: el primer byte posterior al contador, ahora de la ECU del motor.
        // NOTA: según SAE J1979 (§7.9.4 y §8.9.4) el InfoType 0A es el NOMBRE de la ECU, no su dirección.
        internal static string? InterpretarEcuAddress(string respuesta) {
            try {
                return LeerMensajes(respuesta, "090A")
                    .Where(m => m.Nrc == null && m.Datos.StartsWith("490A") && m.Datos.Length >= 8)
                    .OrderBy(m => EsEcuMotor(m.Origen) ? 0 : 1).ThenBy(m => m.Origen, StringComparer.Ordinal)
                    .Select(m => m.Datos.Substring(6, 2)).FirstOrDefault();
            } catch (InvalidDataException) {
                return null;
            }
        }


        public int? CalibIdMessageCount()
            => LeerConteo09("0903", 3000);


        public int? EcuAddressInt() {
            var hex = EcuAddress();
            if (string.IsNullOrWhiteSpace(hex))
                return null;

            return Convert.ToInt32(hex, 16);
        }


        public string? EcuAddressDescripcion() {
            var hex = EcuAddress();
            if (hex == null) return null;

            return hex.ToUpperInvariant() switch {
                "7E0" or "7E" => "ECU de Motor",
                "7E1" => "ECU de Transmisión",
                "7E2" => "ECU de Emisiones",
                "10" => "Dirección UDS/ISO14229",
                _ => $"Dirección desconocida ({hex})"
            };
        }
        /*
            | CodigoHex | Descripcion             | EsEstandarObd |
            | --------- | ----------------------- | ------------- |
            | 7E0       | ECU Motor (solicitud)   | 1             |
            | 7E8       | ECU Motor (respuesta)   | 1             |
            | 7E1       | ECU Transmisión         | 1             |
            | 7E9       | ECU Transmisión (resp.) | 1             |
            | 7E2       | ECU Emisiones / Otros   | 1             |
            | 10        | Dirección UDS genérica  | 0             |      
         */


        // 017F: máscara de temporizadores y tres contadores de 32 bits.
        public int? TiempoMotorEnMarchaSeg() {
            var datos = ConsultarPid("017F", 5000, 13);
            if (datos == null || (datos[0] & 1) == 0) return null;
            uint segundos = System.Buffers.Binary.BinaryPrimitives.ReadUInt32BigEndian(datos.AsSpan(1));
            return segundos <= int.MaxValue ? (int)segundos : null;
        }
        // PID 015F - Requisitos de emisiones del vehículo
        // public byte? EmissionCode { get; init; }   // valor A crudo
        public byte? RequisitosEmisionesVehiculo() {
            var valor = ReadPidA("015F", 3000);
            if (!valor.HasValue) return null;
            int A = valor.Value;


            return (byte)A;
        }

        public (int A, int B, int C, int D)? ReadPidABCD(string cmd, int timeoutMs = 3000) {
            var datos = ConsultarPid(cmd, timeoutMs, 4);
            return datos == null ? null : (datos[0], datos[1], datos[2], datos[3]);
        }


        public List<int> PidsSoportadosBloque(string cmd, int startPid) {
            var abcd = ReadPidABCD(cmd, 3000);
            var list = new List<int>();

            if (!abcd.HasValue)
                return list;

            int A = abcd.Value.A;
            int B = abcd.Value.B;
            int C = abcd.Value.C;
            int D = abcd.Value.D;

            uint map = (uint)((A << 24) | (B << 16) | (C << 8) | D);

            for (int i = 0; i < 32; i++) {
                int bitIndex = 31 - i;
                bool soportado = ((map >> bitIndex) & 0x1) == 1;
                if (soportado)
                    list.Add(startPid + i);
            }

            return list;
        }








        /*
                0   → se borraron códigos hace nada y casi no se ha usado el coche.
             3–10   → se borraron hace poco, pero el coche ya se ha usado algunos días/trayectos.
                50+ → borrado relativamente antiguo (varias semanas/meses de uso).
                255 → tope; muchos coches se quedan ahí hasta que vuelvas a borrar DTC.


        Cómo lo puedes interpretar en tu trabajo,s ves pocos warm-ups y monitores incompletos, huele a:
                -> "Borraron códigos poco antes de la verificación".
        Si ves muchos warm-ups y monitores completos, sugiere:
                -> 0 "Uso normal desde hace tiempo".
        */
        public int? WarmUpsSinceCodesCleared() {
            var a = ReadPidA("0130", 4000);
            return a.HasValue ? (int?)a.Value : null;
        }

        // Calibration ID(s) (modo 09 PID 04) — puede devolver 1..N IDs
        public string[] ReadCalibrationIds() {
            return LeerInfo09("0904", 16, 8000)
                .Select(id => Encoding.ASCII.GetString(id).TrimEnd('\0', ' '))
                .Where(id => id.Length != 0 && id.All(c => c >= ' ' && c <= '~'))
                .Distinct().ToArray();
        }


        // ELM327 con CAF1: cada respuesta es independiente. Nunca completar una trama
        // con bytes de la línea siguiente sin longitud y secuencia verificables.
        private sealed class Ensamble {
            private readonly int _longitud;
            private readonly StringBuilder _datos = new();
            private int _siguiente;

            public Ensamble(int longitud, int fila) {
                if (longitud <= 0 || longitud > 4095)
                    throw new InvalidDataException("Longitud de respuesta OBD inválida.");
                _longitud = longitud * 2;
                _siguiente = fila;
            }

            public string? Agregar(int fila, string datos) {
                if (fila != _siguiente || datos.Length == 0 || datos.Length % 2 != 0 || !datos.All(IsHex))
                    throw new InvalidDataException("Secuencia OBD inválida o incompleta.");
                _siguiente = (_siguiente + 1) & 15;
                int faltan = _longitud - _datos.Length;
                // La longitud declarada manda. El relleno final puede ser 00, 55, AA, CC o FF.
                _datos.Append(datos, 0, Math.Min(faltan, datos.Length));
                return _datos.Length == _longitud ? _datos.ToString() : null;
            }
        }

        // Origen: identificador CAN (7E8, 18DAF110) o dirección física de la ECU fuera de CAN (10).
        // Vacío si el lector respondió sin encabezados. Nrc: código de una respuesta negativa.
        internal readonly record struct MensajeEcu(string Origen, string Datos, int? Nrc);

        // SUPUESTO (faltan ISO 15765-4 y SAE J2178 en la carpeta): el motor responde como 7E8 en CAN
        // de 11 bits y con dirección física 10 a 17 en CAN de 29 bits, ISO 9141-2, KWP y J1850.
        internal static bool EsEcuMotor(string origen) {
            if (origen == "7E8")
                return true;
            string direccion = origen.Length == 8 && origen.StartsWith("18DAF1") ? origen[6..] : origen;
            return direccion.Length == 2 && direccion[0] == '1' && direccion[1] is >= '0' and <= '7';
        }

        private static List<MensajeEcu> ExigirPositivas(List<MensajeEcu> mensajes, string comando) {
            foreach (var m in mensajes) {
                if (m.Nrc == 0x78)
                    throw new InvalidDataException($"La ECU {m.Origen} no entregó la respuesta final de {comando}.");
                if (m.Nrc != null)
                    throw new InvalidDataException($"Respuesta negativa de {comando}: {m.Datos}.");
            }
            return mensajes;
        }

        internal static List<MensajeEcu> LeerMensajes(string raw, string comando) {
            int fin = raw.IndexOf('>');
            if (fin >= 0) {
                if (!string.IsNullOrWhiteSpace(raw.Substring(fin + 1)))
                    throw new InvalidDataException("Más de una consulta en el búfer del lector.");
                raw = raw.Substring(0, fin);
            }
            var mensajes = new List<MensajeEcu>();
            var pendientes = new Dictionary<string, Ensamble>();
            Ensamble? numerada = null;
            foreach (var linea in ResponseLines(raw, comando)) {
                string valor = Regex.Replace(linea, @"\s+", "").ToUpperInvariant();
                valor = Regex.Replace(valor, @"^(?:SEARCHING\.*|BUSINIT:?\.*OK)", "");
                if (valor.Length == 0)
                    continue;

                string origen = "";
                if (numerada != null) {
                    if (valor.Length < 4 || valor[1] != ':' || !IsHex(valor[0]) || valor.Length > 16)
                        throw new InvalidDataException("Fila ELM incompleta.");
                    var mensaje = numerada.Agregar(Convert.ToInt32(valor[..1], 16), valor[2..]);
                    if (mensaje == null)
                        continue;
                    numerada = null;
                    valor = mensaje;
                } else if (valor.Length == 3 && valor.All(IsHex)) {
                    numerada = new Ensamble(Convert.ToInt32(valor, 16), 0);
                    continue;
                } else {
                    if (valor == "NODATA")
                        throw new InvalidDataException($"El lector respondió NO DATA a {comando}.");
                    if (!valor.All(IsHex))
                        throw new InvalidDataException($"Respuesta inválida de {comando}.");
                    // Con ATH1, separar por identificador de respuesta CAN de 11 o 29 bits.
                    int cabecera = valor.StartsWith("18DAF1") ? 8
                        : valor.StartsWith("7E") && valor.Length >= 3 && valor[2] >= '8' ? 3 : 0;
                    if (cabecera > 0) {
                        origen = valor[..cabecera];
                        var mensaje = LeerCan(origen, valor[cabecera..], pendientes);
                        if (mensaje == null)
                            continue;
                        valor = mensaje;
                    } else {
                        (origen, valor) = QuitarEncabezadoNoCan(valor, comando);
                    }
                }
                if (valor.Length % 2 != 0)
                    throw new InvalidDataException($"Byte incompleto en {comando}.");

                int? nrc = null;
                if (valor.StartsWith("7F")) {
                    if (valor.Length != 6 || valor.Substring(2, 2) != comando[..2])
                        throw new InvalidDataException($"Respuesta negativa de {comando}: {valor}.");
                    nrc = Convert.ToInt32(valor[4..], 16);
                }
                // La respuesta final sustituye a la "respuesta en proceso" de la misma ECU.
                mensajes.RemoveAll(m => m.Origen == origen && m.Nrc == 0x78);
                // Servicio (11) o PID (12) no soportado por esta ECU: otra puede responder (Tabla 10).
                // El consumidor exige al menos una respuesta positiva.
                if (nrc is 0x11 or 0x12)
                    continue;
                mensajes.Add(new MensajeEcu(origen, valor, nrc));
            }
            if (numerada != null || pendientes.Count > 0)
                throw new InvalidDataException($"Faltan datos en la respuesta de {comando}.");
            return mensajes;
        }

        // SAE J1979 §6.3.5, Tabla 17: tres bytes de encabezado, datos y verificación.
        // El tercer byte es la dirección física de la ECU que responde.
        //   48 6B dd  ISO 9141-2 y J1850 a 10.4 kbit/s    41 6B dd  J1850 a 41.6 kbit/s
        //   10LLLLLL F1 dd  ISO 14230-4, con LLLLLL = cantidad de datos
        private static (string Origen, string Datos) QuitarEncabezadoNoCan(string valor, string comando) {
            if (valor.Length < 10 || valor.Length > 22 || valor.Length % 2 != 0)
                return ("", valor);
            byte[] b = Convert.FromHexString(valor);
            bool kwp = (b[0] & 0xC0) == 0x80 && b[1] == 0xF1;
            if (!kwp && !(b[0] is 0x48 or 0x41 && b[1] == 0x6B))
                return ("", valor);
            byte servicio = Convert.ToByte(comando[..2], 16);
            bool conocido = b[3] == servicio + 0x40 || (b[3] == 0x7F && b.Length > 5 && b[4] == servicio);
            int n = b.Length - 1;
            byte suma = 0;
            for (int i = 0; i < n; i++)
                suma += b[i];
            bool integra = kwp ? b[n] == suma && (b[0] & 0x3F) == n - 3
                : b[0] == 0x41 ? b[n] == Crc8J1850(b, n)
                : b[n] == suma || b[n] == Crc8J1850(b, n);
            if (conocido && integra)
                return (valor.Substring(4, 2), valor[6..^2]);
            // "41 6B ..." sin encabezado también es la respuesta legítima al PID 01 6B.
            if (comando.Length >= 4 && valor.StartsWith($"{servicio + 0x40:X2}{comando[2..4]}"))
                return ("", valor);
            throw new InvalidDataException($"Encabezado o verificación incorrectos en {comando}.");
        }

        // CRC de SAE J1850: polinomio 1D, inicio FF y complemento final.
        private static byte Crc8J1850(byte[] datos, int cantidad) {
            int crc = 0xFF;
            for (int i = 0; i < cantidad; i++) {
                crc ^= datos[i];
                for (int bit = 0; bit < 8; bit++)
                    crc = (crc & 0x80) != 0 ? ((crc << 1) ^ 0x1D) & 0xFF : crc << 1;
            }
            return (byte)(crc ^ 0xFF);
        }

        private static string? LeerCan(string origen, string trama, Dictionary<string, Ensamble> pendientes) {
            if (trama.Length < 4 || trama.Length > 16 || trama.Length % 2 != 0)
                throw new InvalidDataException("Longitud de trama CAN inválida.");
            int pci = Convert.ToInt32(trama[..2], 16);
            if (pci >> 4 == 2) {
                if (!pendientes.TryGetValue(origen, out var parcial))
                    throw new InvalidDataException("Continuación CAN sin inicio de la misma ECU.");
                var mensaje = parcial.Agregar(pci & 15, trama[2..]);
                if (mensaje == null && trama.Length != 16)
                    throw new InvalidDataException("Continuación CAN truncada.");
                if (mensaje != null)
                    pendientes.Remove(origen);
                return mensaje;
            }
            if (pendientes.ContainsKey(origen))
                throw new InvalidDataException("Nueva respuesta CAN antes de completar la anterior.");
            if (pci is >= 1 and <= 7 && trama.Length >= 2 + pci * 2)
                return trama.Substring(2, pci * 2);
            if (pci >> 4 != 1 || trama.Length != 16)
                throw new InvalidDataException("Inicio de trama CAN inválido.");
            int longitud = Convert.ToInt32(trama[1..4], 16);
            if (longitud <= 7)
                throw new InvalidDataException("Longitud ISO-TP inválida.");
            var inicio = new Ensamble(longitud, 0);
            inicio.Agregar(0, trama[4..]);
            pendientes.Add(origen, inicio);
            return null;
        }
        internal static List<string> ProcesarRawDtc(string raw, string modo, bool? can = null) {
            string cabecera = modo.ToUpperInvariant() switch {
                "03" => "43",
                "07" => "47",
                "0A" => "4A",
                _ => throw new ArgumentException("Modo DTC inválido.", nameof(modo))
            };
            // Conservar las repeticiones entre ECU para contrastar el total con 0101.
            var codigos = new List<string>();
            bool respondio = false;
            foreach (var (_, mensaje, _) in ExigirPositivas(LeerMensajes(raw, modo.ToUpperInvariant()), modo)) {
                if (!mensaje.StartsWith(cabecera) || mensaje.Length < 4)
                    throw new InvalidDataException($"Respuesta incompleta de {modo}.");
                string datos = mensaje.Substring(2);
                // CAN incluye cantidad. En protocolos anteriores cada DTC ocupa dos bytes.
                // §§7.3 y 8.3: sin contador en protocolos previos a CAN, con contador en CAN.
                bool conCantidad = datos.Length % 4 == 2;
                if (can.HasValue && can.Value != conCantidad)
                    throw new InvalidDataException($"Formato de DTC incompatible con el protocolo en {modo}.");
                if (conCantidad) {
                    int cantidad = Convert.ToInt32(datos.Substring(0, 2), 16);
                    datos = datos.Substring(2);
                    if (datos.Length != cantidad * 4)
                        throw new InvalidDataException($"Longitud incorrecta en {modo}.");

                }
                for (int i = 0; i < datos.Length; i += 4) {
                    var codigo = datos.Substring(i, 4);
                    if (codigo == "0000") {
                        if (conCantidad)
                            throw new InvalidDataException($"Código faltante en {modo}.");
                        continue;
                    }
                    codigos.Add(DecodificarDtc(codigo));
                }
                respondio = true;
            }
            if (!respondio)
                throw new InvalidDataException($"No se recibió respuesta al modo {modo}.");
            return codigos.OrderBy(x => x).ToList();
        }

        private static string DecodificarDtc(string hex4) {
            if (string.IsNullOrWhiteSpace(hex4) || hex4.Length != 4)
                return "";
            int b1 = Convert.ToInt32(hex4.Substring(0, 2), 16);
            int b2 = Convert.ToInt32(hex4.Substring(2, 2), 16);

            char sistema = (b1 & 0xC0) switch {
                0x00 => 'P',
                0x40 => 'C',
                0x80 => 'B',
                0xC0 => 'U',
                _ => 'P'
            };
            int primerDigito = (b1 & 0x30) >> 4;
            int segundoDigito = b1 & 0x0F;
            return $"{sistema}{primerDigito}{segundoDigito:X}{b2:X2}";
        }

        public List<string> ReadStoredDtcs(string rawModo03 = "03")
            => LeerDtcs(rawModo03);

        public List<string> ReadCurrentDtcs(string rawModo07 = "07")
            => LeerDtcs(rawModo07);  // modo 07 → respuesta 47

        public List<string> ReadPermanentDtcs(string rawModo0A = "0A")
            => LeerDtcs(rawModo0A);  // modo 0A → respuesta 4A


        // ====== Monitor Status (PID 01 01) ======
        public sealed class MonitorStatus {
            public bool MIL { get; init; }
            public int DtcCount { get; init; }
            // NombreMonitor -> (available, complete)
            public Dictionary<string, (bool available, bool complete)> Monitors { get; init; } =
                new(StringComparer.OrdinalIgnoreCase);
        }

        /// <summary>
        /// PID 0905 (Service 09 InfoType 05):
        /// MessageCount de CVN. Indica cuántos mensajes/entradas de CVN vendrán al consultar 0906.
        /// Devuelve null si no hay dato.
        /// </summary>
        public int? ReadCvnMessageCount(int timeoutMs = 4000)
            => LeerConteo09("0905", timeoutMs);

        /// <summary>
        /// PID 0906 (Service 09 InfoType 06):
        /// Lee CVN(s). Usa 0905 como guía si está disponible.
        /// Retorna lista de CVN en hex de 8 caracteres (4 bytes).
        /// </summary>
        public string ReadCvnsRobusto(int? expected, int timeoutMs0906 = 10_000)
            => string.Join(" || ", LeerCvns(expected, timeoutMs0906));
        private static bool IsHex(char c) {
            c = char.ToUpperInvariant(c);
            return (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F');
        }


        public MonitorStatus? ReadStatus() {
            try {
                return LeerEstadoRequerido();
            } catch (Exception e) {
                SivevLogger.Error($"Error al leer monitores OBD: {e.Message}");
                return null;
            }
        }

        internal MonitorStatus LeerEstadoRequerido() {
            // Limpia formato y consulta PID 01 01
            ExecRaw("ATCAF1", 600);
            ExecRaw("ATH1", 600);   // identificar a cada ECU
            ExecRaw("ATS0", 600);
            ExecRaw("ATAT1", 600);

            if (_uds)
                return LeerEstadoUds();

            string respuesta = EjecutarComando("0101", 4000, true);
            if (SinRespuesta(respuesta, "0101") && DetectarUdsEnProtocoloActual())
                return LeerEstadoUds();
            return InterpretarEstado(respuesta)
                ?? throw new InvalidDataException("0101: falta la respuesta 41 01 con los cuatro bytes de estado.");
        }

        internal static MonitorStatus? InterpretarEstado(string respuesta) {
            var tramas = new List<ReadinessFrame>();
            foreach (var (_, linea, _) in ExigirPositivas(LeerMensajes(respuesta, "0101"), "0101")) {
                if (!linea.StartsWith("4101") || linea.Length != 12)
                    return null;
                tramas.Add(new ReadinessFrame {
                    Raw = linea.Substring(0, 12),
                    A = Convert.ToByte(linea.Substring(4, 2), 16),
                    B = Convert.ToByte(linea.Substring(6, 2), 16),
                    C = Convert.ToByte(linea.Substring(8, 2), 16),
                    D = Convert.ToByte(linea.Substring(10, 2), 16)
                });
            }
            if (tramas.Count == 0)
                return null;
            // SAE J1979 §6.2.1: procesar todas las respuestas. La tabla de monitores
            // obligatorios se aplica después, según el tipo de SBD y el vehículo.
            var status = new MonitorStatus {
                MIL = tramas.Any(t => (t.A & 0x80) != 0),
                DtcCount = tramas.Sum(t => t.A & 0x7F)
            };

            void Registrar(string nombre, int bit, byte soportados, byte pendientes) {
                if ((soportados & (1 << bit)) == 0) {
                    status.Monitors.TryAdd(nombre, (false, true));
                    return;
                }
                bool completo = (pendientes & (1 << bit)) == 0;
                if (status.Monitors.TryGetValue(nombre, out var previo) && previo.available)
                    completo &= previo.complete;
                status.Monitors[nombre] = (true, completo);
            }

            foreach (var trama in tramas) {
                Registrar("MISFIRE_MONITORING", 0, trama.B, (byte)(trama.B >> 4));
                Registrar("FUEL_SYSTEM_MONITORING", 1, trama.B, (byte)(trama.B >> 4));
                Registrar("COMPONENT_MONITORING", 2, trama.B, (byte)(trama.B >> 4));
                var mapa = trama.CompressionIgnition ? MonitoresCompresion : MonitoresChispa;
                foreach (var (nombre, bit) in mapa)
                    Registrar(nombre, bit, trama.C, trama.D);
            }
            return status;
        }


        private static readonly (string nombre, int bit)[] MonitoresChispa = {
            ("CATALYST_MONITORING", 0),
            ("HEATED_CATALYST_MONITORING", 1),
            ("EVAPORATIVE_SYSTEM_MONITORING", 2),
            ("SECONDARY_AIR_SYSTEM_MONITORING", 3),
            ("AC_REFRIGERANT_MONITORING", 4),
            ("OXYGEN_SENSOR_MONITORING", 5),
            ("OXYGEN_SENSOR_HEATER_MONITORING", 6),
            ("EGR_VVT_SYSTEM_MONITORING", 7),
        };

        private static readonly (string nombre, int bit)[] MonitoresCompresion = {
            ("NMHC_CATALYST_MONITORING", 0),
            ("NOX_SCR_AFTERTREATMENT_MONITORING", 1),
            ("BOOST_PRESSURE_MONITORING", 2),
            ("EXHAUST_GAS_SENSOR_MONITORING", 3),
            ("PM_FILTER_MONITORING", 4),
            ("EGR_VVT_SYSTEM_MONITORING", 7),
        };

        /*
         FUNCIONES AGREGADAS 19/08/2026: Lectura de parámetros de motor (PID 01 02) y otros PIDs extendidos.
         */

        public decimal? Lambda() {
            var ab = ReadPidAB("0144", 4000);
            if (!ab.HasValue) return null;

            return Math.Round(
                ((256 * ab.Value.A) + ab.Value.B) / 32768m,
                3);
        }

        public decimal? STFT_B2() {
            var A = ReadPidA("0108", 4000);
            if (!A.HasValue) return null;
            return Math.Round((A.Value - 128) * 100m / 128m, 2);
        }

        public decimal? LTFT_B2() {
            var A = ReadPidA("0109", 4000);
            if (!A.HasValue) return null;
            return Math.Round((A.Value - 128) * 100m / 128m, 2);
        }

        public decimal? O2_B2S1_Voltage() {
            var ab = ReadPidAB("0118", 3000);
            if (!ab.HasValue) return null;

            return Math.Round(ab.Value.A / 200m, 3);
        }

        public decimal? O2_B2S2_Voltage() {
            var ab = ReadPidAB("0119", 3000);
            if (!ab.HasValue) return null;
            return Math.Round(ab.Value.A / 200m, 3);
        }

        public short? MAP() {
            var A = ReadPidA("010B", 5000);
            if (!A.HasValue) return null;

            return (short)A.Value;
        }

        public decimal? RelativeAcceleratorPedalPosition() {
            var A = ReadPidA("015A", 3000);
            if (!A.HasValue) return null;

            return Math.Round(A.Value * 100m / 255m, 2);
        }

        public decimal? AbsoluteLoadValue() {
            var ab = ReadPidAB("0143", 3000);
            if (!ab.HasValue) return null;

            int raw = (256 * ab.Value.A) + ab.Value.B;

            return Math.Round(raw * 100m / 255m, 2);
        }

        public short? AmbientAirTemperature() {
            var A = ReadPidA("0146", 5000);
            if (!A.HasValue) return null;

            return (short)(A.Value - 40);
        }

        public short? EngineOilTemperature() {
            var A = ReadPidA("015C", 5000);
            if (!A.HasValue) return null;

            return (short)(A.Value - 40);
        }

        public short? EngineCoolantTemperature() {
            var A = ReadPidA("0105", 5000);
            if (!A.HasValue) return null;

            return (short)(A.Value - 40);
        }

        public short? IntakeAirTemperature() {
            var A = ReadPidA("010F", 5000);
            if (!A.HasValue) return null;

            return (short)(A.Value - 40);
        }


        //Valores dudosos

        private decimal? ReadCatalystTemperature(string pid) {
            var ab = ReadPidAB(pid, 5000);

            if (!ab.HasValue)
                return null;

            double temp =
        ((256 * ab.Value.A) + ab.Value.B) / 10.0 - 40;

            return (decimal)Math.Round(temp, 1);
        }
        //CatalystTemp
        public decimal? B2S1() => ReadCatalystTemperature("013D");
        public decimal? B2S2() => ReadCatalystTemperature("013F");
        public decimal? B1S1() => ReadCatalystTemperature("013C");
        public decimal? B1S2() => ReadCatalystTemperature("013E");


        private decimal? ReadWidebandVoltage(string pid, int timeout = 4000) {
            var abcd = ReadPidABCD(pid, timeout);
            if (!abcd.HasValue)
                return null;
            double voltage = ((256 * abcd.Value.C) + abcd.Value.D) / 8192.0;
            return (decimal)Math.Round(voltage, 3);
        }
        public decimal? B1S1_V() => ReadWidebandVoltage("0124");
        public decimal? B1S2_V() => ReadWidebandVoltage("0125");
        public decimal? B2S1_V() => ReadWidebandVoltage("0128");
        public decimal? B2S2_V() => ReadWidebandVoltage("0129");


        public byte[]? ReadPidBytes(string pid, int timeout, int expectedBytes)
            => ConsultarPid(pid, timeout, expectedBytes);
        private short? ReadEgt(string pid, int sensor, int timeout = 5000) {
            var data = ReadPidBytes(pid, timeout, 9);
            if (data == null || data.Length < 9)
                return null;
            int sensorBit = sensor - 1;
            // El sensor no está soportado
            if ((data[0] & (1 << sensorBit)) == 0)
                return null;
            int index = 1 + ((sensor - 1) * 2);
            int msb = data[index];
            int lsb = data[index + 1];
            int raw = (msb << 8) | lsb;
            // FFFF no lo aceptamos como una temperatura válida
            if (raw == 0xFFFF)
                return null;
            double tempC = raw / 10.0 - 40.0;
            return (short)Math.Round(tempC);
        }

        // ===== Identificación del lector OBD (ELM327 / STN) =====
        // Los comandos AT/ST consultan el adaptador, no el vehículo.

        private static IEnumerable<string> ResponseLines(string response, string command) {
            string echo = Regex.Replace(command, @"\s+", "").ToUpperInvariant();

            foreach (string raw in response.Split(new[] { '\r', '\n', '>' },
                                                   StringSplitOptions.RemoveEmptyEntries)) {
                string line = raw.Trim();
                if (line.Length == 0 ||
                    Regex.Replace(line, @"\s+", "").ToUpperInvariant() == echo)
                    continue;

                yield return line;
            }
        }
        public static bool? IsPidSupported(byte[]? mask, int pid, int startPid) {
            int index = pid - startPid;

            if (index < 0 || index >= 32)
                throw new ArgumentOutOfRangeException(nameof(pid), "PID fuera del bloque.");

            if (mask == null)
                return null;

            if (mask.Length != 4)
                throw new ArgumentException("La máscara debe contener cuatro bytes.", nameof(mask));

            return (mask[index / 8] & (0x80 >> (index % 8))) != 0;
        }

        private string? ReadAdapterText(string command, int timeoutMs = 3000) {
            foreach (string line in ResponseLines(ExecRaw(command, timeoutMs), command)) {
                if (Regex.IsMatch(line,
                    @"^(?:\?|OK|NO DATA|STOPPED|ERROR|BUS ERROR|CAN ERROR|BUFFER FULL|DATA ERROR|UNABLE TO CONNECT|SEARCHING\.*|BUS INIT.*|LV RESET|ACT ALERT|NOT SUPPORTED|UNKNOWN COMMAND)$",
                    RegexOptions.IgnoreCase))
                    continue;

                return line;
            }

            return null;
        }

        public short? EGT_B1S1() => ReadEgt("0178", 1);
        public short? EGT_B1S2() => ReadEgt("0178", 2);
        public short? EGT_B2S1() => ReadEgt("0179", 1);
        public short? EGT_B2S2() => ReadEgt("0179", 2);

    }



}
