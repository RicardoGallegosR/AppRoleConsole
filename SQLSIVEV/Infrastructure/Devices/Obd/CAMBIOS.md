# Lectura con varias ECU: resumen de cambios

Copia corregida de `Elm327.cs`, `RBGR.cs` y `Humos.cs`. `ObdTxtLogger.cs` no cambia. Los originales de `Obd/` siguen intactos. El detalle línea por línea está en `cambios.diff`.

**Falta probar en vehículo.** Todo se probó con un lector y unas ECU simulados.

## Qué se corrigió

| Problema en el código original | Corrección | Fuente |
|---|---|---|
| Se leía con `ATH0`, sin saber qué ECU contestaba | `ATH1` en `Elm327.cs`, `RBGR.cs` y `Humos.cs`. Las tramas se agrupan por ECU, aunque lleguen intercaladas | J1979 §6.2.1, p. 21 |
| Solo se entendían encabezados CAN | Se leen también los de ISO 9141-2, KWP y J1850, y se comprueba su suma o CRC | J1979 Tabla 17, p. 51 |
| Un relleno distinto de 00 invalidaba CAL ID y CVN | Manda la longitud declarada. Se acepta cualquier relleno | Supuesto sobre ISO 15765-2 |
| Si dos ECU daban valores distintos, RPM, velocidad, temperatura y otros PID quedaban vacíos | Se toma el valor de la ECU del motor. Si no se identifica y hay discrepancia, sigue quedando vacío | Supuesto sobre la dirección del motor |
| `7F0978` se trataba como error | Se repite la consulta hasta 30 s, hasta tener la respuesta final | J1979 §6.2.4.3, pp. 38-46 y Tabla 11, p. 47 |
| Fuera de CAN, el segundo CVN causaba error y dos ECU mezclaban sus CAL ID | Cada ECU se arma por separado con su propia numeración | J1979 §7.9.3.3, p. 83 |

También se corrigió lo siguiente, encontrado al revisar:

- **`7F0121` en monitores.** La ECU pide repetir la consulta. Antes se perdía toda la lectura. Ahora se repite hasta cinco veces (Tabla 11, p. 47).
- **Máscara `0900` fuera de CAN.** Trae un byte adicional (Tabla 91, p. 82). `Humos.cs` la rechazaba y no leía VIN, CAL ID ni CVN.
- **`0903` y `0905`.** Con varias ECU ahora se suma el total. Antes quedaban vacíos si eran distintos y contaban una sola ECU si eran iguales.
- **VIN.** Se ignora el de un módulo sin programar. Si dos ECU dan VIN válidos distintos, no se elige ninguno.

## Métodos modificados en Elm327.cs (para integrar con J1979-2)

- **Modificados:** `EjecutarComando`, `Initialize` (ahora `showHeaders = true` por omisión), `InterpretarInfo09`, `ReadVin`, `InterpretarPid`, `EcuAddress`, `CalibIdMessageCount`, `ReadCvnMessageCount`, `Ensamble.Agregar`, `LeerMensajes`, `LeerCan`, `ProcesarRawDtc`, `LeerEstadoRequerido`, `InterpretarEstado`.
- **Nuevos:** `EnviarYLeer` (el cuerpo anterior de `EjecutarComando`), `ClasificarEspera`, `InterpretarInfo09PorEcu`, `SumarConteo09`, `LeerConteo09`, `InterpretarEcuAddress`, `MensajeEcu`, `EsEcuMotor`, `ExigirPositivas`, `QuitarEncabezadoNoCan`, `Crc8J1850`.
- **Atención:** `LeerMensajes` ahora devuelve `List<MensajeEcu>` (origen, datos y código negativo). Las respuestas negativas ya no lanzan error ahí, sino en `ExigirPositivas`.

En `RBGR.cs` cambian las líneas 199 y 244-245. En `Humos.cs`, las líneas 160, 165, 167 y 170.

## Pruebas simuladas

El lector simulado contesta por un puerto serie virtual a `RBGR.SpSetObd` y a `Humos.PrepararAsync` / `LeerActualAsync` completos. La transmisión contesta antes que el motor, con las tramas intercaladas.

| Escenario | Original | Corregido |
|---|---|---|
| CAN 11 bits, una ECU, relleno 00 | Bien | Bien |
| CAN 11 bits, una ECU, relleno AA | Sin CAL ID ni CVN | Bien |
| CAN 11 bits, dos ECU, relleno 00 | Sin RPM, velocidad, temperatura ni CAL ID | Bien |
| CAN 11 y 29 bits, dos ECU, relleno AA | Lo anterior y sin CVN | Bien |
| Dos ECU con `7F0978` | Igual que la fila anterior | Bien |
| Dos ECU con `7F0121` en `0101` | Se pierde toda la lectura en `SpSetObd` | Bien |
| ISO 9141-2, una ECU | Sin CVN; en humos, sin VIN, CAL ID ni CVN | Bien |
| ISO 9141-2, J1850 VPW y KWP, dos ECU | Varios datos vacíos | Bien |
| J1850 PWM, dos ECU | No se ejecutó | Bien |

Además pasan 22 casos de interpretación: relleno 00, 55, AA, CC y FF, trama perdida, respuesta incompleta y suma incorrecta, entre otros. No se probaron el muestreo de humos de 30 s ni la aplicación completa: las clases que no están en la carpeta (modelos, bitácora) se sustituyeron por versiones mínimas.

En `pruebas/`, `sim.py` es el lector, `Program.cs` los casos y `run.sh` los ejecuta. Los tres esperan la estructura `orig/`, `fix/` y `t/`.

## Supuestos por comprobar

1. **ECU del motor.** `7E8` en CAN de 11 bits, y dirección `10` a `17` en los demás casos. Faltan ISO 15765-4 y SAE J2178.
2. **Armado de tramas CAN.** Se siguió el formato conocido de ISO 15765-2, que no está en la carpeta.
3. **Espera tras `7F0978`.** Se supone que el lector deja de escuchar al mostrar `>` y que la ECU acepta que se repita la consulta. J1979 no confirma esto último para CAN.
4. **Lector.** Una [hoja técnica del ELM327](https://www.scantool.net/scantool/downloads/103/elm327dsh.pdf) consultada en línea indica que `ATH1` muestra los bytes de control y de verificación, y que `ATST00` restablece la espera. No se comprobó en el STN1130 ni en lectores clonados.

## Pendientes fuera de este cambio

- **Otros usos de `ExecRaw`.** Si otra parte de la aplicación interpreta su texto, ahora recibirá encabezados.
- **`Dir_ECU`.** Usa `090A`, que según J1979 es el nombre de la ECU, no su dirección. Se conserva el mismo valor.
- **`Combustible0907Id`.** `0907` cuenta mensajes de desempeño en uso (J1979, p. 90), no el tipo de combustible. No se modificó.
- **CVN sin respuesta inmediata en ISO 9141-2 y J1850.** La norma pide reintentar hasta un minuto (pp. 38 y 40). No se agregó.
