using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using SQLSIVEV.Infrastructure.Utils;

namespace SQLSIVEV.Infrastructure.Devices.Obd {
    // SAE J1979-2 (OBDonUDS) sobre ISO 15765-4.
    // Referencias: J1979-2 (abr-2026) Tabla 3 p. 19, Figura 4 p. 24, §8.3 pp. 46-52,
    // §8.7 pp. 57-59, §8.10 pp. 78-82 y §9.1.4 p. 89.
    public sealed partial class Elm327 {
        // Estado normal de encabezados fuera de las lecturas de este archivo (ver Initialize).
        private const string EncabezadosHabituales = "ATH1";

        private const string DidProtocolo = "22F810";
        private const string DidMonitores = "22F501";

        // true: el vehículo contestó como J1979-2. Un vehículo solo usa una de las dos normas
        // (J1979-2 §7.2.1, nota), así que se conserva hasta el siguiente Initialize.
        private bool _uds;

        /// true cuando el vehículo se está leyendo con SAE J1979-2.
        public bool EsJ1979_2 => _uds;

        /// Código J1979-2 completo. Codigo conserva el formato de cinco caracteres de J1979;
        /// TipoFalla es el tercer byte (Failure Type Byte) y Estado el byte statusOfDTC.
        public readonly record struct DtcUds(string Ecu, string Codigo, byte TipoFalla, byte Estado);

        #region Detección

        private static bool Contiene4100(string respuesta)
            => respuesta.Replace(" ", "").Contains("4100", StringComparison.OrdinalIgnoreCase);

        // Cualquier carácter interrumpe el comando en curso del adaptador.
        private void CancelarComando() {
            _port.Write("\r");
            ReadUntilPrompt(2000);
            SafeDrain();
        }

        // La búsqueda automática del adaptador no encontró un vehículo J1979. Se prueban los dos
        // CAN de 500 kbps (11 y 29 bits) que usa la secuencia J1979-2 del ejemplo J1699-5.
        private bool DetectarUds() {
            foreach (string protocolo in new[] { "ATSP6", "ATSP7" }) {
                ExecRaw(protocolo, 1500);
                if (RespondeUds()) {
                    _uds = true;
                    _can = true;
                    _logger?.Info($"Vehículo SAE J1979-2 detectado con {protocolo}.");
                    return true;
                }
            }
            ExecRaw("ATSP0", 4500);     // dejar el adaptador como lo deja Initialize
            return false;
        }

        private bool DetectarUdsEnProtocoloActual() {
            // Solo en CAN confirmado: en J1850, ISO 9141-2 y KWP no existe J1979-2.
            if (_can != true || !RespondeUds())
                return false;
            _uds = true;
            _can = true;
            _logger?.Info("El vehículo no contesta J1979 y sí J1979-2.");
            return true;
        }

        // 22F810 = 01 es la identificación de la norma. El registro "Mavelik 2026" no la consulta,
        // por lo que también se acepta una respuesta válida a 22F501.
        private bool RespondeUds() {
            try {
                if (ConsultarUds(DidProtocolo, 3000).Any(r => r.Datos.StartsWith("62F81001")))
                    return true;
            } catch (Exception ex) when (ex is InvalidDataException or TimeoutException) {
                _logger?.Error($"{DidProtocolo}: {ex.Message}");
            }
            try {
                return InterpretarEstadoUds(ConsultarUds(DidMonitores, 4000)) != null;
            } catch (Exception ex) when (ex is InvalidDataException or TimeoutException) {
                _logger?.Error($"{DidMonitores}: {ex.Message}");
                return false;
            }
        }

        // Silencio o "servicio no soportado". Una respuesta dañada NO cuenta como silencio.
        internal static bool SinRespuesta(string respuesta, string comando) {
            bool hubo = false;
            foreach (string linea in ResponseLines(respuesta, comando)) {
                string valor = Regex.Replace(linea, @"\s+", "").ToUpperInvariant();
                if (valor.StartsWith("SEARCHING..."))
                    valor = valor["SEARCHING...".Length..];
                if (valor.Length == 0)
                    continue;
                if (valor is not ("NODATA" or "UNABLETOCONNECT") &&
                    !Regex.IsMatch(valor, $"^(?:(?:18DAF1[0-9A-F]{{2}}|7E[89A-F])03)?7F{comando[..2]}11(?:[0-9A-F]{{2}})*$"))
                    return false;
                hubo = true;
            }
            return hubo;
        }

        #endregion

        #region Transporte

        // Tabla 4: $01 PID xx pasa a $22 DID $F4xx. Los datos conservan longitud y escala según
        // el ejemplo J1699-5; una longitud distinta se rechaza en InterpretarPid.
        // Las máscaras de $09 (0900, 0920...) pasan a $22 DID $F8xx (§8.9.1, p. 68).
        private string ComandoPid(string cmd)
            => !_uds ? cmd
                : cmd.StartsWith("01") ? "22F4" + cmd[2..]
                : cmd.StartsWith("09") && Convert.ToInt32(cmd[2..], 16) % 0x20 == 0 ? "22F8" + cmd[2..]
                : cmd;

        // La respuesta a 22F501 siempre ocupa varias tramas. Sin encabezados, las de dos ECU se
        // mezclan sin remedio; por eso estas consultas aseguran ATH1 aunque otro método lo haya cambiado.
        private List<(string Ecu, string Datos)> ConsultarUds(string cmd, int timeoutMs) {
            ExecRaw("ATH1", 600);
            try {
                return InterpretarUds(EjecutarComando(cmd, timeoutMs, true), cmd);
            } finally {
                ExecRaw(EncabezadosHabituales, 600);
            }
        }

        // Una respuesta positiva completa por ECU. Lista vacía = ninguna ECU contestó.
        internal static List<(string Ecu, string Datos)> InterpretarUds(string raw, string cmd) {
            string sid = cmd[..2];
            // $22 repite el DID completo; $19 repite subfunción y grupo (59 42 33 / 59 55 33).
            string prefijo = (sid == "22" ? "62" : "59") + cmd[2..6];
            var respuestas = new List<(string Ecu, string Datos)>();
            var pendientes = new Dictionary<string, Ensamble>();
            var enEspera = new HashSet<string>();

            int fin = raw.IndexOf('>');
            foreach (string linea in ResponseLines(fin < 0 ? raw : raw[..fin], cmd)) {
                string valor = Regex.Replace(linea, @"\s+", "").ToUpperInvariant();
                if (valor.StartsWith("SEARCHING..."))
                    valor = valor["SEARCHING...".Length..];
                if (valor is "" or "NODATA")
                    continue;
                if (!valor.All(IsHex))
                    throw new InvalidDataException($"Respuesta inválida de {cmd}: {valor}.");

                int cabecera = valor.StartsWith("18DAF1") ? 8
                    : Regex.IsMatch(valor, "^7E[89A-F]") ? 3 : 0;
                if (cabecera == 0) {
                    // Adaptador que ignora ATH1: solo es interpretable si no hay tramas mezcladas.
                    return ExigirPositivas(LeerMensajes(raw, cmd), cmd)
                        .Select(m => (Ecu: "", Datos: ValidarPrefijo(m.Datos, prefijo, cmd))).ToList();
                }
                if (valor.Length <= cabecera)
                    throw new InvalidDataException($"Trama vacía en {cmd}.");

                string ecu = valor[..cabecera];
                string? mensaje = LeerCan(ecu, valor[cabecera..], pendientes);
                if (mensaje == null)
                    continue;

                if (mensaje.StartsWith("7F")) {
                    if (mensaje.Length != 6 || mensaje[2..4] != sid)
                        throw new InvalidDataException($"Respuesta negativa inválida de {cmd}: {mensaje}.");
                    switch (mensaje[4..]) {
                        case "78":                          // en proceso: falta la definitiva
                            enEspera.Add(ecu);
                            continue;
                        case "11" or "12" or "31":          // esta ECU no lo soporta
                            enEspera.Remove(ecu);
                            continue;
                        default:
                            throw new InvalidDataException($"La ECU {ecu} rechazó {cmd}: {mensaje}.");
                    }
                }
                enEspera.Remove(ecu);
                if (respuestas.Any(r => r.Ecu == ecu))
                    throw new InvalidDataException($"La ECU {ecu} contestó dos veces a {cmd}.");
                respuestas.Add((ecu, ValidarPrefijo(mensaje, prefijo, cmd)));
            }
            if (pendientes.Count > 0)
                throw new InvalidDataException($"Faltan datos en la respuesta de {cmd}.");
            if (enEspera.Count > 0)
                throw new InvalidDataException($"{cmd}: sin respuesta definitiva de {string.Join(", ", enEspera)}.");
            return respuestas;
        }

        private static string ValidarPrefijo(string mensaje, string prefijo, string cmd)
            => mensaje.StartsWith(prefijo) ? mensaje
                : throw new InvalidDataException($"Respuesta inesperada a {cmd}: {mensaje}.");

        #endregion

        #region Identificación (22 F8xx)

        // §8.9.2.4 y Tablas 78 a 86: los mismos datos que el servicio 09, sin el byte de cantidad.
        // Cada ECU entrega uno o más registros completos de ancho fijo. La ECU del motor va primero.
        internal static List<byte[]> InterpretarInfo22(List<(string Ecu, string Datos)> respuestas, string did, int ancho) {
            var registros = new List<byte[]>();
            foreach (var (ecu, datos) in MotorPrimero(respuestas)) {
                byte[] b = Convert.FromHexString(datos[6..]);
                if (b.Length == 0 || b.Length % ancho != 0)
                    throw new InvalidDataException($"{did}: longitud incorrecta de la ECU {ecu}: {datos}.");
                for (int i = 0; i < b.Length; i += ancho)
                    registros.Add(b[i..(i + ancho)]);
            }
            return registros;
        }

        private static IEnumerable<(string Ecu, string Datos)> MotorPrimero(List<(string Ecu, string Datos)> respuestas)
            => respuestas.OrderBy(r => EsEcuMotor(r.Ecu) ? 0 : 1).ThenBy(r => r.Ecu, StringComparer.Ordinal);

        // Mismo valor que InterpretarEcuAddress: el primer byte del NOMBRE de la ECU, no una dirección.
        private string? LeerEcuAddressUds() {
            try {
                return MotorPrimero(ConsultarUds("22F80A", 3000)).Where(r => r.Datos.Length >= 8)
                    .Select(r => r.Datos.Substring(6, 2)).FirstOrDefault();
            } catch (Exception ex) when (ex is InvalidDataException or TimeoutException) {
                _logger?.Error($"22F80A: {ex.Message}");
                return null;
            }
        }

        #endregion

        #region Monitores (22 F501)

        private MonitorStatus LeerEstadoUds() {
            var estado = InterpretarEstadoUds(ConsultarUds(DidMonitores, 4000))
                ?? throw new InvalidDataException("22F501: ninguna ECU reportó el estado de la MIL y los monitores.");
            // RBGR.cs no tiene dónde guardar este monitor: su estado queda en la bitácora.
            var (soportado, completo) = estado.Monitors["EXHAUST_GAS_SENSOR_MONITORING"];
            string aviso = "22F501: sensor de gases de escape "
                + (!soportado ? "no soportado" : completo ? "completado" : "no completado")
                + ". No se registra como sensor de oxígeno.";
            _logger?.Info(aviso);
            SivevLogger.Information(aviso);
            return estado;
        }

        // F501 lleva seis bytes. A = MIL y cantidad de DTC, igual que en 0101. En B a F, los bits
        // 0-3 indican soporte y los bits 4-7 "no completado" del mismo monitor.
        // J1979-2 remite el detalle a J1979-DA, que no está disponible: los bits salen del ejemplo
        // J1699-5 (PIDTable.h, 0xF501) y concuerdan con las Tablas 26 y 27 de J1979-2.
        private static readonly (string nombre, int octeto, int bit)[] MonitoresF501 = {
            ("MISFIRE_MONITORING", 1, 0),
            ("FUEL_SYSTEM_MONITORING", 1, 1),
            ("COMPONENT_MONITORING", 1, 2),
            ("ENGINE_COOLING_SYSTEM_MONITORING", 1, 3),
            ("CATALYST_MONITORING", 2, 0),
            ("NMHC_CATALYST_MONITORING", 2, 1),
            ("HEATED_CATALYST_MONITORING", 2, 2),
            ("NOX_SCR_AFTERTREATMENT_MONITORING", 2, 3),
            ("EVAPORATIVE_SYSTEM_MONITORING", 3, 0),
            ("SECONDARY_AIR_SYSTEM_MONITORING", 3, 1),
            ("BOOST_PRESSURE_MONITORING", 3, 2),
            ("PM_FILTER_MONITORING", 3, 3),
            ("EXHAUST_GAS_SENSOR_MONITORING", 4, 0),
            ("CRANKCASE_VENTILATION_MONITORING", 4, 1),
            // F501 separa EGR y VVT; la aplicación guarda uno solo. Queda completo si ambos lo están.
            ("EGR_VVT_SYSTEM_MONITORING", 4, 2),
            ("EGR_VVT_SYSTEM_MONITORING", 4, 3),
            ("DIRECT_OZONE_REDUCTION_MONITORING", 5, 0),
            ("COLD_START_EMISSION_REDUCTION_MONITORING", 5, 1),
            ("NOX_ADSORBER_MONITORING", 5, 2),
            ("OTHER_MONITORING", 5, 3),
        };

        internal static MonitorStatus? InterpretarEstadoUds(List<(string Ecu, string Datos)> respuestas) {
            if (respuestas.Count == 0)
                return null;
            var tramas = new List<byte[]>();
            foreach (var (ecu, datos) in respuestas) {
                if (datos.Length != 18)
                    throw new InvalidDataException($"22F501: longitud incorrecta de la ECU {ecu}: {datos}.");
                tramas.Add(Convert.FromHexString(datos[6..]));
            }

            var status = new MonitorStatus {
                MIL = tramas.Any(t => (t[0] & 0x80) != 0),
                DtcCount = tramas.Sum(t => t[0] & 0x7F)
            };
            foreach (var t in tramas) {
                foreach (var (nombre, octeto, bit) in MonitoresF501) {
                    if ((t[octeto] & (1 << bit)) == 0) {
                        status.Monitors.TryAdd(nombre, (false, true));
                        continue;
                    }
                    bool completo = (t[octeto] & (0x10 << bit)) == 0;
                    if (status.Monitors.TryGetValue(nombre, out var previo) && previo.available)
                        completo &= previo.complete;
                    status.Monitors[nombre] = (true, completo);
                }
            }

            // F501 reporta "sensor de gases de escape", no "sensor de oxígeno". Se conserva con su nombre
            // y no se copia a OXYGEN_SENSOR_MONITORING: RBGR.cs guarda Sso = 4 (no incluido). Tampoco se
            // deduce nada sobre el calefactor del sensor ni sobre el A/C.
            return status;
        }

        #endregion

        #region Códigos de falla (servicio 19)

        // Tabla 3: 03 -> 19 42 33 08 02, 07 -> 19 42 33 04 02, 0A -> 19 55 33.
        private static string ComandoDtcUds(string modo) => modo.ToUpperInvariant() switch {
            "03" => "1942330802",
            "07" => "1942330402",
            "0A" => "195533",
            _ => throw new ArgumentException("Modo DTC inválido.", nameof(modo))
        };

        private List<string> LeerDtcs(string modo) {
            if (!_uds) {
                string respuesta = EjecutarComando(modo, 4000, true);
                if (modo == "03" && PermiteSilencioSinDtc(_protocoloObd) && EsSoloSinDatos(respuesta, modo)) {
                    // SAE J1979 (2017) §7.3.1 y tabla 10: sin DTC, la ECU puede no contestar al modo 03.
                    // El silencio solo vale si 0101, consultado después, responde y suma 0 DTC en todas
                    // las ECU. Si 0101 falla, su excepción se propaga y la lectura sigue siendo un error.
                    int dtc = LeerEstadoRequerido().DtcCount;
                    if (dtc != 0)
                        throw new InvalidDataException($"Sin respuesta al modo 03, pero 0101 indica {dtc} DTC.");
                    return new List<string>();
                }
                // RBGR lee 03 antes que 0101: aquí se descubre un vehículo que contestó 0100 pero
                // no los demás servicios. 07 y 0A no prueban, porque 0A es opcional en J1979.
                if (modo != "03" || !SinRespuesta(respuesta, modo) || !DetectarUdsEnProtocoloActual())
                    return ProcesarRawDtc(respuesta, modo, _can);
            }
            // Se conservan las repeticiones para contrastar el total con F501, como en J1979.
            return ReadDtcsUds(modo).Select(d => d.Codigo).OrderBy(c => c).ToList();
        }

        // ATDPN: 1 = SAE J1850 PWM, 2 = SAE J1850 VPW, 3 = ISO 9141-2.
        // ISO 14230-4 (4 y 5) y CAN deben contestar aunque no haya DTC.
        internal static bool PermiteSilencioSinDtc(string? protocolo) => protocolo is "1" or "2" or "3";

        // Verdadero solo si NO DATA es la respuesta completa. Un error de bus, una trama
        // parcial o la falta del indicador '>' no cuentan como silencio de la ECU.
        internal static bool EsSoloSinDatos(string raw, string comando) {
            var lineas = ResponseLines(raw, comando)
                .Select(l => Regex.Replace(l, @"\s+", "").ToUpperInvariant())
                .Select(l => Regex.Replace(l, @"^(?:SEARCHING\.*|BUSINIT:?\.*OK)", ""))
                .Where(l => l.Length != 0)
                .ToList();
            return lineas.Count == 1 && lineas[0] == "NODATA";
        }

        /// Códigos con ECU, tipo de falla y estado. modo: 03 confirmados, 07 pendientes, 0A permanentes.
        public List<DtcUds> ReadDtcsUds(string modo) {
            string cmd = ComandoDtcUds(modo);
            var respuestas = ConsultarUds(cmd, 6000);
            if (respuestas.Count == 0)
                throw new InvalidDataException($"No se recibió respuesta a {cmd}.");
            var codigos = InterpretarDtcUds(respuestas, cmd);
            foreach (var d in codigos)
                _logger?.Info($"{cmd}: ECU {d.Ecu} {d.Codigo}-{d.TipoFalla:X2} estado {d.Estado:X2}");
            return codigos;
        }

        internal static List<DtcUds> InterpretarDtcUds(List<(string Ecu, string Datos)> respuestas, string cmd) {
            var codigos = new List<DtcUds>();
            foreach (var (ecu, datos) in respuestas) {
                byte[] b = Convert.FromHexString(datos);
                var (formato, inicio, ancho) = cmd.StartsWith("1942") ? EncabezadoPorMascara(b, cmd) : EncabezadoPermanentes(b, cmd);
                for (int i = inicio; i < b.Length; i += ancho) {
                    int dtc = i + ancho - 4;                // con gravedad, el DTC empieza un byte después
                    // §8.3.1: 000000 con estado 00 es relleno, no un código.
                    if (b[dtc] == 0 && b[dtc + 1] == 0 && b[dtc + 2] == 0)
                        continue;
                    if (formato != 0x04)
                        throw new InvalidDataException($"{cmd}: la ECU {ecu} usa el formato de DTC {formato:X2}, no soportado (solo SAE J2012-DA, 04).");
                    codigos.Add(new DtcUds(ecu, DecodificarDtc(Convert.ToHexString(b, dtc, 2)), b[dtc + 2], b[dtc + 3]));
                }
            }
            return codigos;
        }

        // Tabla 38: 59 42 33, máscara de estado, máscara de gravedad, formato y registros de 5 bytes.
        private static (byte formato, int inicio, int ancho) EncabezadoPorMascara(byte[] b, string cmd)
            => b.Length >= 6 && (b.Length - 6) % 5 == 0 ? (b[5], 6, 5)
                : throw new InvalidDataException($"Longitud incorrecta en {cmd}.");

        // Tabla 95: 59 55 33, máscara de estado, formato y registros de 4 bytes. Así contesta el
        // registro "Mavelik 2026" y así lo lee J1699-5. El ejemplo de la Tabla 97 contradice a la
        // Tabla 95 e incluye gravedad (02, formato 04, registros de 5); también se acepta mientras
        // no sea ambiguo.
        private static (byte formato, int inicio, int ancho) EncabezadoPermanentes(byte[] b, string cmd) {
            bool tabla95 = b.Length >= 5 && (b.Length - 5) % 4 == 0;
            bool tabla97 = b.Length >= 6 && (b.Length - 6) % 5 == 0 && b[4] == 0x02 && b[5] is 0x04 or 0x02;
            if (tabla95 && (b[4] == 0x04 || !tabla97))
                return (b[4], 5, 4);
            if (tabla97 && !tabla95)
                return (b[5], 6, 5);
            throw new InvalidDataException($"Longitud o formato incorrecto en {cmd}.");
        }

        #endregion
    }
}
