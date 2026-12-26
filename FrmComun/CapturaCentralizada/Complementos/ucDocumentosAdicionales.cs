using DPFP_SMA.Utils;
using FrmComun.Utils;
using SQLSIVEV.Domain.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Globalization;

namespace FrmComun.CapturaCentralizada.Complementos {
    public partial class ucDocumentosAdicionales : UserControl {
        public event EventHandler? AgregarClick;




        public void CargarDocumentos(IEnumerable<DocumentoAdicionalDto> documentos) {
            dgvDocumentos.DataSource = null;
            dgvDocumentos.DataSource = documentos.ToList();

            dgvDocumentos.ClearSelection();
        }

        public ucDocumentosAdicionales() {
            InitializeComponent();
            ConfiguracionDGV();

            btnAgregar.Click += (s, e) => AgregarClick?.Invoke(this, e);
            dgvDocumentos.DataError += dgvDocumentos_DataError;
            dgvDocumentos.CellValidating += dgvDocumentos_CellValidating;
        }

        private void ConfiguracionDGV() {
            dgvDocumentos.AutoGenerateColumns = false;
            dgvDocumentos.AllowUserToAddRows = false;
            dgvDocumentos.AllowUserToDeleteRows = false;
            dgvDocumentos.AllowUserToResizeRows = false;
            dgvDocumentos.RowHeadersVisible = false;
            dgvDocumentos.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            dgvDocumentos.MultiSelect = false;
            dgvDocumentos.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
            dgvDocumentos.BackgroundColor = Color.White;
            dgvDocumentos.BorderStyle = BorderStyle.None;

            dgvDocumentos.Columns.Clear();

            dgvDocumentos.Columns.Add(
                new DataGridViewTextBoxColumn {
                    Name = "TipoDocumento",
                    HeaderText = "Tipo de Documento",
                    DataPropertyName = nameof(DocumentoAdicionalDto.TituloFolioDocumento),
                    FillWeight = 130,
                    ReadOnly = true
                });

            dgvDocumentos.Columns.Add(
                new DataGridViewTextBoxColumn {
                    Name = "Referencia",
                    HeaderText = "Referencia",
                    DataPropertyName = nameof(DocumentoAdicionalDto.Referencia),
                    FillWeight = 100,
                    ReadOnly = true
                });

            dgvDocumentos.Columns.Add(
                new DataGridViewTextBoxColumn {
                    Name = "ValorReferencia",
                    HeaderText = "Valor de Referencia",
                    DataPropertyName = nameof(DocumentoAdicionalDto.ValorReferencia),
                    FillWeight = 120
                });

            dgvDocumentos.Columns.Add(
                new DataGridViewTextBoxColumn {
                    Name = "Fecha",
                    HeaderText = "Fecha",
                    DataPropertyName = nameof(DocumentoAdicionalDto.Fecha),
                    FillWeight = 80,
                    ValueType = typeof(DateTime),
                    DefaultCellStyle = new DataGridViewCellStyle {
                        Format = "yyyy/MM/dd",
                        Alignment = DataGridViewContentAlignment.MiddleCenter

                    }
                });
        }

        public bool TryObtenerDocumentos(out List<DocumentoAdicionalDto> documentos, out string mensaje) {

            documentos = new List<DocumentoAdicionalDto>();
            mensaje = string.Empty;

            // Confirma la edición de la celda actual.
            if (!dgvDocumentos.EndEdit()) {
                mensaje = "Debe corregir el valor que está editando.";
                return false;
            }

            if (dgvDocumentos.DataSource is not List<DocumentoAdicionalDto> lista) {
                mensaje = "No se encontraron documentos adicionales.";
                return false;
            }

            foreach (var documento in lista) {

                if (string.IsNullOrWhiteSpace(documento.ValorReferencia)) {
                    mensaje = $"Debe capturar el valor de referencia del documento: {documento.TituloFolioDocumento}.";
                    Mostrar.Mensaje("Valor de referencia requerido", mensaje);
                    return false;
                }

                if (documento.Fecha.Date <= new DateTime(1900, 1, 1) || documento.Fecha.Date > DateTime.Today) {
                    mensaje = $"Debe capturar una fecha válida para el documento: {documento.TituloFolioDocumento}.";
                    Mostrar.Mensaje("Fecha inválida", mensaje);
                    return false;
                }
            }

            documentos = lista;
            return true;
        }

        private void dgvDocumentos_CellContentClick(object sender, DataGridViewCellEventArgs e) {
            if (e.RowIndex < 0)
                return;

            if (dgvDocumentos.Columns[e.ColumnIndex].Name == "Escanear") {
                var row = dgvDocumentos.Rows[e.RowIndex];

                string tipoDocumento =
            row.Cells["TipoDocumento"].Value?.ToString() ?? "";
            }
        }


        private void dgvDocumentos_DataError(object? sender, DataGridViewDataErrorEventArgs e) {
            Mostrar.Mensaje("Error de formato",
                "Se ha producido un error de formato en la tabla de documentos. Por favor, verifique los datos y vuelva a intentarlo." +
                $"\nError de formato en dgvDocumentos." +
                $"\nFila: {e.RowIndex}, Columna: {e.ColumnIndex}." +
                $"\nDetalle: {e.Exception}");

            SivevLogger.Error(
                $"Error de formato en dgvDocumentos. " +
                $"Fila: {e.RowIndex}, Columna: {e.ColumnIndex}. " +
                $"Detalle: {e.Exception}",
                SivevOrigen.Captura
            );

            e.ThrowException = false;
        }
        private void dgvDocumentos_CellValidating(object? sender, DataGridViewCellValidatingEventArgs e) {

            if (e.RowIndex < 0 ||
                dgvDocumentos.Columns[e.ColumnIndex].Name != "Fecha")
                return;

            string valor = e.FormattedValue?.ToString()?.Trim() ?? string.Empty;

            if (!DateTime.TryParseExact(valor,"yyyy/MM/dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime fecha) ||
                fecha < new DateTime(1900, 1, 1) || fecha > DateTime.Today) {

                dgvDocumentos.Rows[e.RowIndex].ErrorText =  "Ingrese una fecha válida entre 1900/01/01 y la fecha actual.";
                e.Cancel = true;
                return;
            }
            dgvDocumentos.Rows[e.RowIndex].ErrorText = string.Empty;
        }
    }
}
