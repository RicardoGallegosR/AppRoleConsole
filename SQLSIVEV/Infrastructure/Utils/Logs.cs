using SQLSIVEV.Infrastructure.Devices.Obd;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace SQLSIVEV.Infrastructure.Utils {
    public sealed class Logs {
        // Respaldo local si la estación tiene desactivada la traza completa o falla el archivo de sesión.
        internal static void RegistrarFalloObd(string mensaje) {
            try {
                var ahora = DateTime.Now;
                string carpeta = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "SIVEV", "LogsOBD");
                Directory.CreateDirectory(carpeta);
                File.AppendAllText(Path.Combine(carpeta, $"DiagnosticoOBD-{ahora:yyyy-MM-dd}.log"),
                    $"{ahora:HH:mm:ss.fff} {mensaje}{Environment.NewLine}");
            } catch (Exception ex) {
                SivevLogger.Warning($"No se pudo escribir el diagnóstico local OBD: {ex.Message}");
            }
        }

        public static string CrearRutaLogObd(string placa, string verificacionId, string centroServidor) {
            string servidor = $"SIVSRV{centroServidor}";
            string rutaServidor = $@"\\{servidor}\SIVEV_LogsOBD";
            string rutaLocal = @"C:\SIVEV\LogsOBD";
            string fecha = DateTime.Now.ToString("yyyy-MM-dd");
            string hora = DateTime.Now.ToString("HHmmss");

            placa = LimpiarNombreArchivo(placa).ToUpperInvariant();
            verificacionId = LimpiarNombreArchivo(verificacionId).ToUpperInvariant();

            try {
                string carpetaServidor = Path.Combine(rutaServidor, fecha);
                Directory.CreateDirectory(carpetaServidor);

                return Path.Combine(carpetaServidor, $"{placa}_{verificacionId}_{hora}.txt");
            } catch (Exception ex){
                SivevLogger.Warning($"Error al crear ruta de log en servidor: {ex.Message}");
                ObdTxtLogger.LimpiarLogsAntiguos(rutaLocal, 15);
                string carpetaLocal = Path.Combine(rutaLocal, fecha);
                Directory.CreateDirectory(carpetaLocal);

                return Path.Combine( carpetaLocal, $"{placa}_{verificacionId}_{hora}_LOCAL.txt" );
            }
        }

        private static string LimpiarNombreArchivo(string texto) {
            if (string.IsNullOrWhiteSpace(texto))
                return "SIN_DATO";

            foreach (char c in Path.GetInvalidFileNameChars()) {
                texto = texto.Replace(c, '_');
            }
            return texto.Trim();
        }
    }
}
