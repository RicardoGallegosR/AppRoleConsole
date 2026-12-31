USE [Sivev]
GO

/****** Objeto: Table [Lecturas].[HumosDetalles] Fecha de script: 30/12/2026 03:01:15 p. m. ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO

CREATE TABLE Lecturas.HumosDetalles(
	[HumosDetallesId] [uniqueidentifier] NOT NULL,
	[LecturaHumosSBDId] [uniqueidentifier] NOT NULL,
	[RPM] [smallint] NULL,
	[Voltaje] [decimal](6, 3) NULL,
	[Fecha] [datetime2](3) NOT NULL,
	[Activo] [bit] NOT NULL,
 CONSTRAINT [PK_Lecturas_HumosDetalles] PRIMARY KEY CLUSTERED 
(
	[HumosDetallesId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY]
GO

ALTER TABLE [Lecturas].[HumosDetalles] ADD  DEFAULT (newsequentialid()) FOR [HumosDetallesId]
GO

ALTER TABLE [Lecturas].[HumosDetalles] ADD  DEFAULT (getdate()) FOR [Fecha]
GO

ALTER TABLE [Lecturas].[HumosDetalles] ADD  DEFAULT ((1)) FOR [Activo]
GO

ALTER TABLE [Lecturas].[HumosDetalles]  WITH CHECK ADD  CONSTRAINT [FK_HumosDetalles_HumosSBD] FOREIGN KEY([LecturaHumosSBDId])
REFERENCES [Lecturas].[HumosSBD] ([LecturaHumosSBDId])
GO

ALTER TABLE [Lecturas].[HumosDetalles] CHECK CONSTRAINT [FK_HumosDetalles_HumosSBD]
GO


