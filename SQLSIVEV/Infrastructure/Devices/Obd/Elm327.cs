using SQLSIVEV.Infrastructure.Utils;
using System;
using System.Diagnostics;
using System.Globalization;
using System.IO.Ports;
using System.Linq;
using System.Reflection.Emit;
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
    public sealed class Elm327 : IDisposable {
        private readonly SerialPort _port;
        private readonly IObdLogger? _logger;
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
        public string ExecRaw(string cmd, int timeoutMs = 1500) {
            SafeDrain();                 // limpia basura previa
            _logger?.RawTx(cmd);
            _port.Write(cmd + "\r");
            var resp = ReadUntilPrompt(timeoutMs);
            _logger?.RawRx(resp);
            var clean = Clean(resp);
            SafeDrain();                 // opcional: deja limpio para el siguiente
            return clean;
        }

        public void Initialize(bool showHeaders = false) {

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
            var r0100 = ExecRaw("0100", 10_000);

            // (opcional pero MUY recomendable) validar 41 00
            // si no hay 4100, repetir 1 vez con settle
            if (!r0100.Replace(" ", "").Contains("4100", StringComparison.OrdinalIgnoreCase)) {
                Thread.Sleep(200);
                r0100 = ExecRaw("0100", 10_000);
            }

            SafeDrain();
        }

        public string WaitAndGetProtocolText(int maxTries = 4, int settleMs = 150) {
            string proto = "";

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

                // A0 = no negociado / no determinado
                if (!proto.Contains("(A0", StringComparison.OrdinalIgnoreCase))
                    break;
            }

            //SivevLogger.Information($"Lectura PID 0100 valor {proto}");
            return proto;
        }
        public short? ReadRpmShort() {
            var resp = ExecRaw("010C", 5_000);
            var compact = resp.Replace(" ", "").Replace("\r", "").Replace("\n", "");
            int idx = compact.IndexOf("410C", StringComparison.OrdinalIgnoreCase);

            if (idx < 0 || compact.Length < idx + 8)
                return null;

            try {
                int a = Convert.ToInt32(compact.Substring(idx + 4, 2), 16);
                int b = Convert.ToInt32(compact.Substring(idx + 6, 2), 16);

                return (short)(((a << 8) | b) / 4);
            } catch {
                return null;
            }
        }


        public int? ReadRpm() {
            var resp = ExecRaw("010C", 5_000); // puede tardar más según protocolo
            // Busca "41 0C A B" (con o sin espacios)
            var compact = resp.Replace(" ", "").Replace("\n", "");
            var idx = compact.IndexOf("410C", StringComparison.OrdinalIgnoreCase);
            if (idx < 0 || compact.Length < idx + 8) return null;

            try {
                int A = Convert.ToInt32(compact.Substring(idx + 4, 2), 16);
                int B = Convert.ToInt32(compact.Substring(idx + 6, 2), 16);
                //SivevLogger.Information($"Lectura PID 010C valor A: {A}, B: {B}");
                return ((A << 8) | B) / 4;
            } catch { return null; }
        }

        public uint? ReadOdometer01A6(int timeoutMs = 5000) {
            var resp = ExecRaw("01A6", timeoutMs);

            // Limpieza mínima de basura típica de ELM
            var compact = resp
                                .Replace(" ", "")
                                .Replace("\n", "")
                                .Replace("\r", "")
                                .Replace(">", "")
                                .Replace("SEARCHING...", "", StringComparison.OrdinalIgnoreCase);

            // Si no hay data
            if (compact.IndexOf("NODATA", StringComparison.OrdinalIgnoreCase) >= 0)
                return null;

            // Buscamos "41A6" (respuesta de modo 01)
            var idx = compact.IndexOf("41A6", StringComparison.OrdinalIgnoreCase);

            // Necesitamos 4 bytes después de 41A6 => 8 hex chars
            // Total requerido desde idx: "41A6" (4 chars) + "AABBCCDD" (8 chars) = 12 chars
            if (idx < 0 || compact.Length < idx + 12)
                return null;

            try {
                // Extrae A B C D (cada uno 1 byte en hex)
                byte A = Convert.ToByte(compact.Substring(idx + 4, 2), 16);
                byte B = Convert.ToByte(compact.Substring(idx + 6, 2), 16);
                byte C = Convert.ToByte(compact.Substring(idx + 8, 2), 16);
                byte D = Convert.ToByte(compact.Substring(idx + 10, 2), 16);

                // Ensamble big-endian: A es el MSB
                uint odoKm = ((uint)A << 24) | ((uint)B << 16) | ((uint)C << 8) | D;

                //SivevLogger.Information($"PID 01A6 odómetro: {odoKm} km (bytes: {A:X2} {B:X2} {C:X2} {D:X2})");
                return odoKm;
            } catch (Exception ex) {
                SivevLogger.Warning($"Error leyendo PID 01A6. Resp: {resp}.- {ex}");
                return null;
            }
        }



        public short? ReadSpeedKmh() {
            var resp = ExecRaw("010D", 3_000);
            var compact = resp.Replace(" ", "").Replace("\n", "").Replace("\r", "");
            var idx = compact.IndexOf("410D", StringComparison.OrdinalIgnoreCase);
            if (idx < 0 || compact.Length < idx + 6) return null;
            try {
                int v = Convert.ToInt32(compact.Substring(idx + 4, 2), 16);
                //SivevLogger.Information($"Lectura PID 010D valor V: {v} km/h");
                return (short)v; // km/h
            } catch { return null; }
        }

        #region Lectura de vin

        // Lee VIN (modo 09 PID 02), concatenando frames 49 02 01/02/03
        public string? ReadVin() {
            // Salida limpia para modo 09
            ExecRaw("ATCAF1", 600);  // auto-format
            ExecRaw("ATH0", 600);  // sin headers
            ExecRaw("ATS0", 600);  // sin espacios
            ExecRaw("ATAT1", 600);  // adaptive timing
            ExecRaw("ATST96", 600);  // un poco más de espera (ISO/KWP)

            var resp = ExecRaw("0902", 10000);

            // Tokeniza en bytes hex de 2 dígitos
            var hex = Regex.Matches(resp, "[0-9A-Fa-f]{2}")
                        .Select(m => m.Value.ToUpperInvariant())
                        .ToList();

            // parts["01"], "02", "03", "04"... se crean on-demand
            var parts = new Dictionary<string, List<byte>>();

            for (int i = 0; i + 2 < hex.Count; i++) {
                if (hex[i] == "49" && hex[i + 1] == "02" && Regex.IsMatch(hex[i + 2], "^0[0-9A-F]$")) {
                    string part = hex[i + 2];   // "01","02","03","04",...
                    if (!parts.TryGetValue(part, out var list)) {
                        list = new List<byte>(8);
                        parts[part] = list;
                    }

                    int j = i + 3;
                    bool maybeSkipLength = (part == "01"); // algunas ECUs ponen longitud aquí

                    while (j < hex.Count) {
                        // ¿nuevo bloque 49 02 xx? Entonces termina esta parte
                        if (j + 2 < hex.Count && hex[j] == "49" && hex[j + 1] == "02" &&
                            Regex.IsMatch(hex[j + 2], "^0[0-9A-F]$"))
                            break;

                        if (byte.TryParse(hex[j], NumberStyles.HexNumber, null, out var b)) {
                            // En parte 01, el primer byte puede ser la longitud total del VIN (0x11=17)
                            if (maybeSkipLength) {
                                maybeSkipLength = false;
                                // Si parece un largo razonable (17..25), lo saltamos.
                                if (b >= 0x11 && b <= 0x19) { j++; continue; }
                                // Si no, lo tratamos como carácter normal y seguimos.
                            }

                            if (b != 0x00) list.Add(b); // ignora padding
                        }
                        j++;
                    }
                    i = j - 1; // avanza el cursor
                }
            }

            // Ensambla partes en orden (01..0F) y corta a 17
            var vinBytes = new List<byte>(24);
            foreach (var p in parts.Keys.OrderBy(k => k)) { // "01","02","03","04",...            
                foreach (var b in parts[p]) {
                    if (b >= 0x20 && b <= 0x7E) { // ASCII visible
                        vinBytes.Add(b);
                        if (vinBytes.Count >= 17) break;
                    }
                }
                if (vinBytes.Count >= 17) break;
            }

            var vin = new string(vinBytes.Select(b => (char)b).ToArray()).Trim().ToUpperInvariant();
            if (vin.Length > 17) vin = vin[..17];

            // Reintento suave si quedó corto (<17) en ISO/KWP
            if (vin.Length < 17) {
                ExecRaw("ATSTA0", 400);       // aún más paciencia
                var resp2 = ExecRaw("0902", 12000);
                if (!string.Equals(resp2, resp, StringComparison.Ordinal)) {
                    // Opcional: podrías reejecutar el mismo parse con resp2 aquí.
                    // Para mantenerlo simple, solo devuelve si quedó válido.
                    // (Si quieres, duplico el parse con resp2 como hicimos arriba.)
                }
            }
            //SivevLogger.Information($"PID 0902 Valor {vin}");
            return string.IsNullOrWhiteSpace(vin) ? null : vin;
        }
        #endregion

        #region Lectura de CVN
        public List<string> ReadCvns() {
            // Configuración similar a ReadVin (modo 09 “limpio”)
            ExecRaw("ATCAF1", 600);  // auto-format
            ExecRaw("ATH1", 600);  // con headers
            ExecRaw("ATS0", 600);  // sin espacios
            ExecRaw("ATAT1", 600);  // adaptive timing
            ExecRaw("ATE0", 600);  // eco off
            ExecRaw("ATST96", 600);  // un poco más de espera
            //////////////////////////////////////////////////////////////////////////////////////////
            var resp = ExecRaw("0906", 10_000); // Modo 09, PID 06 (CVN)

            if (string.IsNullOrWhiteSpace(resp))
                return new List<string>();
            if (resp.IndexOf("NO DATA", StringComparison.OrdinalIgnoreCase) >= 0 ||
                resp.IndexOf("STOPPED", StringComparison.OrdinalIgnoreCase) >= 0 ||
                resp.IndexOf("UNABLE", StringComparison.OrdinalIgnoreCase) >= 0)
                return new List<string>();

            // Tokeniza en bytes hex de 2 dígitos
            var hex = Regex.Matches(resp,"(?i)[0-9a-f]{2}")
                   .Cast<Match>()
                   .Select(m => m.Value.ToUpperInvariant())
                   .ToList();

            var cvnList = new List<string>();

            for (int i = 0; i + 3 < hex.Count; i++) {
                // Buscamos bloques tipo: 49 06 01 / 02 / 03...
                if (hex[i] == "49" && hex[i + 1] == "06" &&
                    Regex.IsMatch(hex[i + 2], "^[0-9A-F]{2}$")) // "01","02","03"...
                {
                    int j = i + 3; // aquí empiezan los bytes de CVN
                    var bytesCvn = new List<string>();

                    // Leemos hasta toparnos con otro "49 06 xx" o fin de datos
                    while (j < hex.Count &&
                          !(j + 2 < hex.Count &&
                            hex[j] == "49" && hex[j + 1] == "06" &&
                            Regex.IsMatch(hex[j + 2], "^[0-9A-F]{2}$"))) {
                        bytesCvn.Add(hex[j]);
                        j++;
                    }


                    // CVN típico: 4 bytes (8 hex). Toma solo los primeros 4 bytes.
                    //if (bytesCvn.Count > 0) {
                    if (bytesCvn.Count >= 4) {
                        // CVN como string hex continuo, ej: "1791BC82"
                        //var cvn = string.Concat(bytesCvn);
                        var cvn = string.Concat(bytesCvn.Take(4)); // ej: "1791BC82"
                        cvnList.Add(cvn);
                    }

                    i = j - 1; // avanzamos el cursor principal
                }
            }

            // Limpieza básica: quitar vacíos y duplicados
            return cvnList
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Distinct()
                .ToList();
        }
        #endregion 


        public double? ReadVoltage() {
            var resp = ExecRaw("ATRV", 2000).Replace(" ", "").Replace("\n", "").Replace("\r", "");
            var m = Regex.Match(resp, @"(\d+(?:\.\d+)?)V", RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            if (double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var v))
                return v;
            return null;
        }
        public decimal? ReadVoltageDecimal() {
            var resp = ExecRaw("ATRV", 2000).Replace(" ", "").Replace("\n", "").Replace("\r", "");
            var m = Regex.Match(resp, @"(\d+(?:\.\d+)?)V", RegexOptions.IgnoreCase);
            if (!m.Success) return null;
            if (double.TryParse(m.Groups[1].Value, NumberStyles.Any, CultureInfo.InvariantCulture, out var v))
                return (decimal)v;
            return null;
        }

        // -- Helper genérico para PIDs 01xx que devuelven A y B (2 bytes) --
        private (int A, int B)? ReadPidAB(string cmd, int timeoutMs = 3000) {
            var resp = ExecRaw(cmd, timeoutMs);
            var compact = resp.Replace(" ", "").Replace("\n", "").Replace("\r", "");
            // cmd "0131" -> buscamos "41 31"
            var pid = "41" + cmd.Substring(2);
            var idx = compact.IndexOf(pid, StringComparison.OrdinalIgnoreCase);
            if (idx < 0 || compact.Length < idx + 8) return null;
            try {
                int A = Convert.ToInt32(compact.Substring(idx + 4, 2), 16);
                int B = Convert.ToInt32(compact.Substring(idx + 6, 2), 16);
                return (A, B);
            } catch { return null; }
        }
        private (int A, int B)? ReadPidABMod09(string cmd, int timeoutMs = 3000) {
            var resp = ExecRaw(cmd, timeoutMs);
            var compact = resp.Replace(" ", "").Replace("\n", "").Replace("\r", "");
            var pid = "49" + cmd.Substring(2);
            var idx = compact.IndexOf(pid, StringComparison.OrdinalIgnoreCase);
            if (idx < 0 || compact.Length < idx + 8) return null;
            try {
                int A = Convert.ToInt32(compact.Substring(idx + 4, 2), 16);
                int B = Convert.ToInt32(compact.Substring(idx + 6, 2), 16);
                return (A, B);
            } catch { return null; }
        }
        private int? ReadPidA(string cmd, int timeoutMs = 3000) {
            var resp = ExecRaw(cmd, timeoutMs);
            var compact = resp.Replace(" ", "").Replace("\n", "").Replace("\r", "").Replace(">", "");
            if (compact.IndexOf("NODATA", StringComparison.OrdinalIgnoreCase) >= 0) return null;

            var pid = "41" + cmd.Substring(2);
            var idx = compact.IndexOf(pid, StringComparison.OrdinalIgnoreCase);
            if (idx < 0 || compact.Length < idx + 6) return null; // "41PPAA" => 6 chars desde idx

            try {
                return Convert.ToInt32(compact.Substring(idx + 4, 2), 16);
            } catch (Exception e){
                SivevLogger.Warning($"Error leyendo PID {cmd}. Resp: {resp}.- {e}");
                return null; 
            }
        }
        private int? ReadPidAMod09(string cmd, int timeoutMs = 3000) {
            var resp = ExecRaw(cmd, timeoutMs);
            var compact = resp.Replace(" ", "").Replace("\n", "").Replace("\r", "").Replace(">", "");
            if (compact.IndexOf("NODATA", StringComparison.OrdinalIgnoreCase) >= 0) return null;

            var pid = "49" + cmd.Substring(2);
            var idx = compact.IndexOf(pid, StringComparison.OrdinalIgnoreCase);
            if (idx < 0 || compact.Length < idx + 6) return null; // "41PPAA" => 6 chars desde idx

            try {
                return Convert.ToInt32(compact.Substring(idx + 4, 2), 16);
            } catch { return null; }
        }

        // Protocolo en texto (y código corto entre paréntesis si hay)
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
            var ab = ReadPidAB("0104", 3000);
            if (!ab.HasValue)
                return null;
            int A = ab.Value.A;
            double load = (A * 100.0) / 255.0;
            //SivevLogger.Information($"PID 0104 Carga calculada del motor: {load} %");
            return load;

            // O si lo quieres entero:
            // return Math.Round(load, 1);
        }

        // PID 011C - OBD requirements to which vehicle is designed
        //public string? NormaObd { get; init; }

        

        public byte? LeerNormativaObdVehiculo() {
            return ReadPidByteA("011C", 9000);
        }
        private byte? ReadPidByteA(string cmd, int timeoutMs = 3000) {
            string resp = ExecRaw(cmd, timeoutMs);
            string compact = resp.Replace(" ", "").Replace("\n", "").Replace("\r", "").Replace(">", "");

            if (compact.Contains("NODATA", StringComparison.OrdinalIgnoreCase)) {
                return null;
            }

            string respuestaPositiva = "41" + cmd.Substring(2);
            int idx = compact.IndexOf(respuestaPositiva, StringComparison.OrdinalIgnoreCase);

            if (idx < 0 || compact.Length < idx + 6) {
                if (compact.Contains( "7F0112", StringComparison.OrdinalIgnoreCase)) {
                    SivevLogger.Warning(    $"El PID {cmd} fue rechazado con NRC 12. Respuesta: {resp}");
                }
                return null;
            }

            try {
                return Convert.ToByte(compact.Substring(idx + 4, 2), 16);
            } catch (Exception e) {
                SivevLogger.Warning($"Error leyendo PID {cmd}. Resp: {resp}. {e}");
                return null;
            }
        }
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
            var ab = ReadPidAB("0111", 5000);
            if (!ab.HasValue)
                return null;

            int A = ab.Value.A;   // A es int

            decimal tps = (A * 100.0m) / 255.0m;

            // Si quieres, lo puedes redondear:
            // tps = Math.Round(tps, 1);

            return tps;
        }


        // PID 010E - Timing Advance (avance de encendido) en grados BTDC
        // public double? TimingAdvance { get; init; } Timing(° BTDC)=2/A​−64
        public double? AvanceEncendido() {
            var ab = ReadPidAB("010E", 3000);
            if (!ab.HasValue)
                return null;

            int A = ab.Value.A;  // A es int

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
            var ab = ReadPidAB("012F", 3000);
            if (!ab.HasValue)
                return null;

            int A = ab.Value.A;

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
            var ab = ReadPidAB("0151", 4000);
            if (!ab.HasValue)
                return null;

            int A = ab.Value.A;

            return A switch {
                1 => "Gasolina",
                2 => "Metanol",
                3 => "Etanol",
                4 => "Diésel",
                5 => "Gas Natural Comprimido (CNG)",
                6 => "Gas Natural Licuado (LNG)",
                7 => "Gas LP (Propano)",
                8 => "Híbrido Gasolina",
                9 => "Híbrido Diésel",
                10 => "Eléctrico",
                11 => "Bifuel (Gasolina)",
                12 => "Bifuel (Metanol)",
                13 => "Bifuel (Etanol)",
                14 => "Bifuel (GLP)",
                15 => "Bifuel (CNG)",
                16 => "Bifuel (LNG)",
                17 => "Bifuel (Propano)",
                18 => "Gasolina + Hidrógeno",
                19 => "Diésel + Hidrógeno",
                20 => "PHEV Gasolina",
                21 => "PHEV Diésel",
                22 => "PHEV Hidrógeno",
                23 => "Híbrido No-Recargable",
                24 => "Hidrógeno (H₂)",
                _ => $"Tipo desconocido (A = {A})"
            };
        }

        // public int? intFuelType { get; init; }

        public byte? byteTipoCombustible0151() {
            var ab = ReadPidAB("0151", 3000);
            if (!ab.HasValue)
                return null;

            int A = ab.Value.A;

            return (byte)A;
        }
        // public int? intTipoCombustible0907 { get; init; }
        public byte? intTipoCombustible0907() {
            var ab = ReadPidABMod09("0907", 9000);
            if (!ab.HasValue)
                return null;

            int A = ab.Value.A;

            return (byte)A;
        }



        public string? EcuAddress() {
            var resp = ExecRaw("090A", 3000);
            if (string.IsNullOrWhiteSpace(resp))
                return null;

            // Compactar respuesta
            var compact = resp.Replace(" ", "").Replace("\n", "").Replace("\r", "").ToUpperInvariant();

            // Buscar "490A"
            int idx = compact.IndexOf("490A", StringComparison.OrdinalIgnoreCase);
            if (idx < 0)
                return null;

            // Debe existir al menos: 49 0A 01 XX
            if (compact.Length < idx + 8)
                return null;

            // Byte después del frame index
            string hex = compact.Substring(idx + 6, 2);

            return hex;
        }


        public int? CalibIdMessageCount() {
            var resp = ExecRaw("0903", 3000);
            if (string.IsNullOrWhiteSpace(resp))
                return null;

            var compact = resp.Replace(" ", "")
                      .Replace("\n", "")
                      .Replace("\r", "")
                      .Replace(">", "")
                      .ToUpperInvariant();

            if (compact.Contains("NODATA", StringComparison.OrdinalIgnoreCase))
                return null;

            int idx = compact.IndexOf("4903", StringComparison.OrdinalIgnoreCase);
            if (idx < 0 || compact.Length < idx + 6) // 49 03 AA
                return null;

            try {
                string hex = compact.Substring(idx + 4, 2);
                return Convert.ToInt32(hex, 16);
            } catch {
                return null;
            }
        }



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


        // PID 017F - Tiempo que el motor ha estado en marcha
        public int? TiempoMotorEnMarchaSeg() {
            var ab = ReadPidAB("017F", 3000);
            if (!ab.HasValue) return null;

            int A = ab.Value.A;
            int B = ab.Value.B;
            return (A << 8) | B; // 256*A + B
        }
        // PID 015F - Requisitos de emisiones del vehículo
        // public byte? EmissionCode { get; init; }   // valor A crudo
        public byte? RequisitosEmisionesVehiculo() {
            var ab = ReadPidAB("015F", 3000);
            if (!ab.HasValue)
                return null;

            int A = ab.Value.A;

            return (byte)A;
        }

        public (int A, int B, int C, int D)? ReadPidABCD(string cmd, int timeoutMs = 3000) {
            var resp = ExecRaw(cmd, timeoutMs);
            if (string.IsNullOrWhiteSpace(resp))
                return null;

            // La respuesta positiva suma 0x40 al servicio y conserva el PID.
            int servicio = Convert.ToInt32(cmd.Substring(0, 2), 16);
            string encabezado = (servicio + 0x40).ToString("X2") + cmd.Substring(2);
            foreach (string linea in ResponseLines(resp, cmd)) {
                string compacta = linea.Replace(" ", "").Replace("\t", "");
                int indice = compacta.IndexOf(encabezado, StringComparison.OrdinalIgnoreCase);
                if (indice < 0)
                    continue;

                int inicio = indice + encabezado.Length;
                if (compacta.Length < inicio + 8)
                    continue;

                if (uint.TryParse(compacta.AsSpan(inicio, 8), NumberStyles.AllowHexSpecifier,
                    CultureInfo.InvariantCulture, out uint datos)) {
                    return ((int)(datos >> 24), (int)(datos >> 16) & 0xFF,
                        (int)(datos >> 8) & 0xFF, (int)datos & 0xFF);
                }
            }
            return null;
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
            // Preparación “limpia” para modo 09
            ExecRaw("ATCAF1", 600);   // formato auto
            ExecRaw("ATH0", 600);   // sin headers
            ExecRaw("ATS0", 600);   // sin espacios
            ExecRaw("ATAT1", 600);
            ExecRaw("ATST64", 600);

            var resp = ExecRaw("0904", 8000);

            var hex = Regex.Matches(resp, "[0-9A-Fa-f]{2}")
                        .Select(m => m.Value.ToUpperInvariant())
                        .ToList();

            var ids = new List<string>();
            var current = new List<byte>();

            void PushCurrent() {
                if (current.Count == 0) return;
                var s = new string(current.Where(b => b >= 0x20 && b <= 0x7E).Select(b => (char)b).ToArray()).Trim();
                if (!string.IsNullOrEmpty(s)) ids.Add(s);
                current.Clear();
            }

            // Lee todas las partes 49 04 01..nn
            for (int i = 0; i + 2 < hex.Count; i++) {
                if (hex[i] == "49" && hex[i + 1] == "04" && Regex.IsMatch(hex[i + 2], "^0[0-9A-F]$")) {
                    int j = i + 3;
                    while (j < hex.Count && !(j + 2 < hex.Count && hex[j] == "49" && hex[j + 1] == "04" && Regex.IsMatch(hex[j + 2], "^0[0-9A-F]$"))) {
                        if (byte.TryParse(hex[j], NumberStyles.HexNumber, null, out var b)) {
                            if (b == 0x00) PushCurrent();   // separador entre múltiples CALID
                            else current.Add(b);
                        }
                        j++;
                    }
                    // al cerrar esta parte, seguimos; la función empuja al final
                    i = j - 1;
                }
            }
            PushCurrent();
            return ids.Distinct().ToArray();
        }


        // MODIFICACION 17/04/2026: Nuevo método robusto para leer DTCs en modo 03/07,
        // compatible con CAN 11/29 e ISO/KWP.
        // Conforme al analisis de logs reales, muchas ECUs envían los DTCs con formatos variados,
        // a veces incluyendo bytes de longitud o padding.
        // Este método maneja esas variaciones de forma segura, extrayendo solo los bytes relevantes
        // y decodificando correctamente los DTCs, eliminando duplicados y evitando falsos positivos
        // por datos basura.
        /*
        private static List<string> ProcesarRawDtc(string raw, string modo) {
            if (string.IsNullOrWhiteSpace(raw))
                return new List<string>();

            string respuestaPositiva = modo switch {
                "03" => "43",
                "07" => "47",
                "0A" => "4A",
                _ => ""
            };
            string respuestaNegativa = $"7F{modo}";
            var lineas = raw
                            .Replace("\r", "\n")
                            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                            .Select(x => x.Trim().Replace(" ", "").ToUpper())
                            .Where(x => x != ">" && x != "NODATA" && x != "SEARCHING...")
                            .Distinct()
                            .ToList();

            // Si solo hubo negación al modo consultado
            if (lineas.Any(x => x.StartsWith(respuestaNegativa)))
                return new List<string>();
            var dtcs = new HashSet<string>();
            foreach (var linea in lineas) {
                if (!linea.StartsWith(respuestaPositiva))
                    continue;
                // Quitar encabezado positivo: 43, 47 o 4A
                
        
        
                var datos = linea.Substring(2);

                // 4300, 4700, 4A00 = sin DTC
                if (datos == "00" || datos.All(c => c == '0'))
                    continue;
                for (int i = 0; i + 4 <= datos.Length; i += 4) {
                    var bloque = datos.Substring(i, 4);
                    if (bloque == "0000")
                        continue;
                    var dtc = DecodificarDtc(bloque);
                    if (!string.IsNullOrWhiteSpace(dtc))
                        dtcs.Add(dtc);
                }
            }
            return dtcs.OrderBy(x => x).ToList();
        }

        */
        /*
         Actualización 17/04/2026: Nuevo método robusto para leer DTCs en modo 03/07
         */
        private static List<string> ProcesarRawDtc(string raw, string modo) {
            if (string.IsNullOrWhiteSpace(raw))
                return new List<string>();

            modo = modo.Trim().ToUpper();

            string respuestaPositiva = modo switch {
                "03" => "43",
                "07" => "47",
                "0A" => "4A",
                _ => ""
            };

            string respuestaNegativa = $"7F{modo}";
            var lineas = raw.Replace("\r", "\n")
                            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                            .Select(x => x.Trim().Replace(" ", "").ToUpper())
                            .Where(x => x != ">" && x != "NODATA" && x != "SEARCHING..." && x != modo)
                            .Distinct()
                            .ToList();

            if (lineas.Any(x => x.StartsWith(respuestaNegativa)))
                return new List<string>();

            var dtcs = new HashSet<string>();

            foreach (var linea in lineas) {
                if (!linea.StartsWith(respuestaPositiva))
                    continue;

                // Quitar respuesta positiva: 43, 47 o 4A
                var datos = linea.Substring(2);

                if (string.IsNullOrWhiteSpace(datos))
                    continue;

                // 4300, 4700, 4A00 = sin DTC
                if (datos == "00" || datos.All(c => c == '0'))
                    continue;

                /*
                    Algunos módulos/adaptadores pueden responder:
                    43 + cantidad + DTCs

                    Ejemplo:
                    43 02 06 50 06 60
                       ^^
                       cantidad = 2

                    Solo se toma como contador si el resto cuadra exactamente:
                    cantidad * 4 caracteres hexadecimales.
                */
                if (datos.Length >= 2) {
                    int posibleCantidad = Convert.ToInt32(datos.Substring(0, 2), 16);
                    int longitudRestante = datos.Length - 2;

                    if (posibleCantidad > 0 && longitudRestante == posibleCantidad * 4) {
                        datos = datos.Substring(2);
                    }
                }

                for (int i = 0; i + 4 <= datos.Length; i += 4) {
                    var bloque = datos.Substring(i, 4);

                    if (bloque == "0000")
                        continue;

                    var dtc = DecodificarDtc(bloque);

                    if (!string.IsNullOrWhiteSpace(dtc))
                        dtcs.Add(dtc);
                }
            }
            return dtcs.OrderBy(x => x).ToList();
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
            => ProcesarRawDtc(ExecRaw(rawModo03), rawModo03);

        public List<string> ReadCurrentDtcs(string rawModo07 = "07")
            => ProcesarRawDtc(ExecRaw(rawModo07), rawModo07);  // modo 07 → respuesta 47

        public List<string> ReadPermanentDtcs(string rawModo0A = "0A")
            => ProcesarRawDtc(ExecRaw(rawModo0A), rawModo0A);  // modo 0A → respuesta 4A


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
        public int? ReadCvnMessageCount(int timeoutMs = 4000) {
            var a = ReadPidAMod09("0905", timeoutMs); // 49 05 XX
            return a.HasValue ? (int?)a.Value : null;
        }

        /// <summary>
        /// PID 0906 (Service 09 InfoType 06):
        /// Lee CVN(s). Usa 0905 como guía si está disponible.
        /// Retorna lista de CVN en hex de 8 caracteres (4 bytes).
        /// </summary>
        public string ReadCvnsRobusto(int? expected, int timeoutMs0906 = 10_000) {

            ExecRaw("ATCAF1", 600);
            ExecRaw("ATH1", 600);
            ExecRaw("ATS0", 600);
            ExecRaw("ATAT1", 600);
            ExecRaw("ATE0", 600);
            ExecRaw("ATST96", 600);

            var resp = ExecRaw("0906", timeoutMs0906);
            if (string.IsNullOrWhiteSpace(resp))
                return string.Empty;

            var bytes = ExtractHexBytes(resp);

            // Para poder leer: 49 06 idx A B C D => 7 bytes
            if (bytes.Count < 7)
                return string.Empty;

            var byIndex = new Dictionary<int, string>();

            for (int i = 0; i <= bytes.Count - 7; i++) {
                if (bytes[i] != 0x49 || bytes[i + 1] != 0x06)
                    continue;

                int idx = bytes[i + 2];
                byte A = bytes[i + 3];
                byte B = bytes[i + 4];
                byte C = bytes[i + 5];
                byte D = bytes[i + 6];

                if (!byIndex.ContainsKey(idx))
                    byIndex[idx] = ToHex8(A, B, C, D);

                if (expected.HasValue && expected.Value > 0 && byIndex.Count >= expected.Value)
                    break;
            }

            if (byIndex.Count == 0)
                return string.Empty;

            var result = byIndex.OrderBy(kv => kv.Key).Select(kv => kv.Value);
            return string.Join(" || ", result);
        }

        // ----------------- Helpers -----------------

        /// <summary>
        /// Extrae bytes hex (00-FF) desde un texto (con o sin espacios/headers/ruido).
        /// </summary>
        private static List<byte> ExtractHexBytes(string text) {
            var list = new List<byte>(256);

            // Filtra únicamente pares hex
            for (int i = 0; i < text.Length - 1; i++) {
                char c1 = text[i];
                char c2 = text[i + 1];

                if (!IsHex(c1) || !IsHex(c2))
                    continue;

                string pair = new string(new[] { c1, c2 });
                if (byte.TryParse(pair, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var b))
                    list.Add(b);

                i++; // saltar el segundo char del par
            }

            return list;
        }

        private static bool IsHex(char c) {
            c = char.ToUpperInvariant(c);
            return (c >= '0' && c <= '9') || (c >= 'A' && c <= 'F');
        }

        private static string ToHex8(byte a, byte b, byte c, byte d)
            => a.ToString("X2") + b.ToString("X2") + c.ToString("X2") + d.ToString("X2");
        
        
        // ACTUALIZACIÓN 20/05/2026:
        // Nuevo método para seleccionar la mejor respuesta de readiness (PID 01 01)
        // en caso de múltiples frames "4101" en la respuesta,
        // lo cual es común en algunas ECUs que envían datos con padding o bytes adicionales.
        // Este método extrae todas las frames válidas, calcula un "readiness score"
        // heurístico basado en la cantidad de monitores disponibles y completos,
        // y selecciona la que tenga el mejor score para interpretar
        // el estado de los monitores.

        private ReadinessFrame? SelectBestReadinessFrame(string compact) {
            return ExtractReadinessFrames(compact)
                .OrderByDescending(f => f.ReadinessScore)
                .FirstOrDefault();
        }
        private List<ReadinessFrame> ExtractReadinessFrames(string compact) {
            var frames = new List<ReadinessFrame>();
            for (int i = 0; i <= compact.Length - 12; i++) {
                if (!compact.Substring(i, 4)
                    .Equals("4101", StringComparison.OrdinalIgnoreCase))
                    continue;
                string raw = compact.Substring(i, 12);
                try {

                    var frame = new ReadinessFrame {
                        Raw = raw,
                        A = Convert.ToByte(raw.Substring(4, 2), 16),
                        B = Convert.ToByte(raw.Substring(6, 2), 16),
                        C = Convert.ToByte(raw.Substring(8, 2), 16),
                        D = Convert.ToByte(raw.Substring(10, 2), 16)
                    };
                    frames.Add(frame);
                } catch(FormatException e) {
                    SivevLogger.Error($"Error al parsear readiness frame: '{raw}' - {e.Message}");
                }
            }
            return frames;
        }

        public MonitorStatus? ReadStatus() {
            try {
                // Limpia formato y consulta PID 01 01
                ExecRaw("ATCAF1", 600);
                ExecRaw("ATH0", 600);
                ExecRaw("ATS0", 600);
                ExecRaw("ATAT1", 600);

                var resp = ExecRaw("0101", 4000);
                var compact = resp.Replace(" ", "").Replace("\r", "").Replace("\n", "");
                
                var best = SelectBestReadinessFrame(compact);
                if (best == null)
                    return null;
                byte A = best.A;
                byte B = best.B;
                byte C = best.C;
                byte D = best.D;
                /* 
                 * Cambio para selecionar la mejor ECU en caso de respuestas múltiples, 
                 * en lugar de buscar el primer "4101" que a veces puede venir con datos basura o padding.
                 *
                //var idx = compact.IndexOf("4101", StringComparison.OrdinalIgnoreCase);
                if (idx < 0 || compact.Length < idx + 12) return null; // necesitamos al menos A..D (4 bytes)

                // Extrae A,B,C,D como bytes
                byte A = Convert.ToByte(compact.Substring(idx + 4, 2), 16);
                byte B = Convert.ToByte(compact.Substring(idx + 6, 2), 16);
                byte C = Convert.ToByte(compact.Substring(idx + 8, 2), 16);
                byte D = Convert.ToByte(compact.Substring(idx + 10, 2), 16);
                */
                var status = new MonitorStatus {
                    MIL = (A & 0x80) != 0,
                    DtcCount = A & 0x7F
                };

                // Heurística estándar: bit 3 de B indica tipo de ignición:
                // 0 = Spark        (gasolina),
                // 1 = Compression  (diésel)
                bool compressionIgnition = (B & 0x08) != 0;

                // Monitores "continuos" (se reportan siempre en B y su "complete" en C)
                void AddCont(string name, int bit) {
                    bool avail = (B & (1 << bit)) != 0;           // B2..B0
                    bool comp  = (B & (1 << (bit + 4))) == 0;     // B6..B4  (0 = completo)
                    status.Monitors[name] = (avail, comp);
                }

                AddCont("MISFIRE_MONITORING", 0);
                AddCont("FUEL_SYSTEM_MONITORING", 1);
                AddCont("COMPONENT_MONITORING", 2);

                // Para los no continuos:
                // Spark(gasolina): disponibilidad en C, complete en D, bits 0..7:
                //          [0]CATALYST,
                //          [1]HEATED_CATALYST,
                //          [2]EVAPORATIVE_SYSTEM,
                //          [3]SECONDARY_AIR_SYSTEM,
                //          [4]A/C_REFRIGERANT,
                //          [5]OXYGEN_SENSOR,
                //          [6]OXYGEN_SENSOR_HEATER,
                //          [7]EGR_VVT_SYSTEM

                // Diesel:  disponibilidad en C, complete en D, bits típicos:
                //          usaremos un mapeo común en la práctica: 
                //          [0].-NMHC_CATALYST,
                //          [1].-NOX_SCR_AFTERTREATMENT,
                //          [2].-BOOST_PRESSURE,
                //          [3].-EXHAUST_GAS_SENSOR,
                //          [4].-PM_FILTER,
                //          [7].-EGR_VVT_SYSTEM
                if (!compressionIgnition) {
                    var sparkMap = new (string name, int bit)[] {
                        ("CATALYST_MONITORING", 0),
                        ("HEATED_CATALYST_MONITORING", 1),
                        ("EVAPORATIVE_SYSTEM_MONITORING", 2),
                        ("SECONDARY_AIR_SYSTEM_MONITORING", 3),
                        ("AC_REFRIGERANT_MONITORING", 4),
                        ("OXYGEN_SENSOR_MONITORING", 5),
                        ("OXYGEN_SENSOR_HEATER_MONITORING", 6),
                        ("EGR_VVT_SYSTEM_MONITORING", 7),
                    };
                    foreach (var (name, bit) in sparkMap) {
                        bool avail = (C & (1 << bit)) != 0;           // C
                        bool comp  = (D & (1 << bit)) == 0;           // D (0 = completo)
                        status.Monitors[name] = (avail, comp);
                    }
                } else {
                    var dieselMap = new (string name, int bit)[] {
                        ("NMHC_CATALYST_MONITORING", 0),
                        ("NOX_SCR_AFTERTREATMENT_MONITORING", 1),
                        ("BOOST_PRESSURE_MONITORING", 2),
                        ("EXHAUST_GAS_SENSOR_MONITORING", 3),
                        ("PM_FILTER_MONITORING", 4),
                        ("EGR_VVT_SYSTEM_MONITORING", 7),
                    };
                    foreach (var (name, bit) in dieselMap) {
                        bool avail = (C & (1 << bit)) != 0;           // C
                        bool comp  = (D & (1 << bit)) == 0;           // D (0 = completo)
                        status.Monitors[name] = (avail, comp);
                    }
                }

                return status;
            } catch (Exception e) {
                SivevLogger.Error($"Error al leer Monitor Status (PID 01 01): {e.Message}");
                return null; // seguridad: nunca truenes la app si la ECU no soporta este PID
            }
        }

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


        public byte[]? ReadPidBytes(string pid, int timeout, int expectedBytes) {
            var resp = ExecRaw(pid, timeout);
            if (string.IsNullOrWhiteSpace(resp))
                return null;

            var isoPayload = new List<byte>();
            // Para respuestas ATH0 tipo:
            // 0:4178...
            // 1:FFFFFFFF...
            var numberedPayload = new List<byte>();
            bool hasNumberedFrames = false;
            int? totalLength = null;
            string[] lines = resp.Replace("\r", "").Split('\n', StringSplitOptions.RemoveEmptyEntries);

            foreach (string rawLine in lines) {
                string line = rawLine.Trim().TrimEnd('>').Replace(" ", "");
                if (string.IsNullOrWhiteSpace(line))
                    continue;

                if (line.Contains("SEARCHING", StringComparison.OrdinalIgnoreCase) ||
                    line.Contains("NODATA", StringComparison.OrdinalIgnoreCase) ||
                    line.Contains("STOPPED", StringComparison.OrdinalIgnoreCase))
                    continue;

                // -------------------------------------------
                // ATH0 + respuesta multilínea del ELM:
                //
                // 00B
                // 0:4178FFFFFFFF
                // 1:FFFFFFFFFF0000
                // -------------------------------------------
                int colon = line.IndexOf(':');
                if (colon >= 0) {
                    string hex = line.Substring(colon + 1);
                    if (hex.Length % 2 != 0 ||
                        !hex.All(Uri.IsHexDigit))
                        continue;
                    hasNumberedFrames = true;
                    for (int i = 0; i < hex.Length; i += 2) {
                        numberedPayload.Add(
                            Convert.ToByte(hex.Substring(i, 2), 16));
                    }
                    continue;
                }

                // -------------------------------------------
                // ATH1 - CAN 29 bits
                //
                // 18DAF111100B4178FFFFFFFF
                // ^^^^^^^^
                // Header CAN de 8 caracteres
                // -------------------------------------------

                if (!line.All(Uri.IsHexDigit))
                    continue;

                // Una trama CAN 29-bit necesita al menos:
                // 8 chars header + PCI
                if (line.Length < 10)
                    continue;

                // Quitamos 18DAF111
                string frameHex = line.Substring(8);

                if (frameHex.Length % 2 != 0)
                    continue;

                var frame = new List<byte>();

                for (int i = 0; i < frameHex.Length; i += 2) {
                    frame.Add(Convert.ToByte(frameHex.Substring(i, 2), 16));
                }

                if (frame.Count == 0)
                    continue;

                byte pci = frame[0];
                int frameType = pci >> 4;

                switch (frameType) {
                    // Single Frame
                    // Ejemplo:
                    // 04 41 0C 0F A0
                    case 0x0: {
                            int length = pci & 0x0F;
                            if (frame.Count < 1 + length)
                                continue;
                            isoPayload.AddRange(
                                frame.Skip(1).Take(length));
                            totalLength = length;
                            break;
                        }

                    // First Frame
                    // Ejemplo:
                    // 10 0B 41 78 FF FF FF FF
                    case 0x1: {

                            if (frame.Count < 2)
                                continue;
                            totalLength =
                                ((pci & 0x0F) << 8) |
                                frame[1];
                            isoPayload.AddRange(
                                frame.Skip(2));
                            break;
                        }

                    // Consecutive Frame
                    // Ejemplo:
                    // 21 FF FF FF FF FF 00 00
                    case 0x2: {
                            isoPayload.AddRange(
                                frame.Skip(1));
                            break;
                        }
                }
                if (totalLength.HasValue &&
                    isoPayload.Count >= totalLength.Value) {
                    isoPayload =  isoPayload.Take(totalLength.Value).ToList();
                    break;
                }
            }
            List<byte> payload = hasNumberedFrames ? numberedPayload : isoPayload;
            if (payload.Count == 0)
                return null;

            // 0178 -> buscamos 41 78
            byte responsePid;
            try {
                responsePid =
                    Convert.ToByte(pid.Substring(2, 2), 16);
            } catch {
                return null;
            }
            for (int i = 0; i <= payload.Count - (expectedBytes + 2); i++) {
                if (payload[i] == 0x41 &&
                    payload[i + 1] == responsePid) {
                    return payload
                        .Skip(i + 2)
                        .Take(expectedBytes)
                        .ToArray();
                }
            }
            return null;
        }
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
