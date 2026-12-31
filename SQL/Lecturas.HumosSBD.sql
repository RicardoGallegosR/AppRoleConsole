USE [Sivev]
GO

/****** Objeto: Table [Lecturas].[HumosSBD] Fecha de script: 30/12/2026 03:01:53 p. m. ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO

CREATE TABLE Lecturas.HumosSBD(
	[LecturaHumosSBDId] [uniqueidentifier] NOT NULL,
	[VerificacionId] [uniqueidentifier] NOT NULL,
	[EstacionId] [uniqueidentifier] NOT NULL,
	[TieneHumo] [bit] NULL,
	[ColorHumoId] [tinyint] NOT NULL,
	[TieneSBD] [bit] NOT NULL,
	[VinObd] [varchar](17) NOT NULL,
	[CalId] [varchar](255) NOT NULL,
	[CVN] [varchar](255) NOT NULL,
	[ProtocoloOBD] [tinyint] NULL,
	[LectorSbdId] [uniqueidentifier] NOT NULL,
	[LectorSBD] [varchar](100) NOT NULL,
	[NumeroSerieLector] [varchar](100) NOT NULL,
	[FirmwareLector] [varchar](100) NOT NULL,
	[PID0900Id] [uniqueidentifier] NOT NULL,
	[PID0100Id] [uniqueidentifier] NOT NULL,
	[PID0120Id] [uniqueidentifier] NOT NULL,
	[PID0140Id] [uniqueidentifier] NOT NULL,
	[Fecha] [datetime] NOT NULL,
	[Activo] [bit] NOT NULL,
 CONSTRAINT [PK_Lecturas_HumosSBD] PRIMARY KEY CLUSTERED 
(
	[LecturaHumosSBDId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY]
GO

ALTER TABLE [Lecturas].[HumosSBD] ADD  DEFAULT (newsequentialid()) FOR [LecturaHumosSBDId]
GO

ALTER TABLE [Lecturas].[HumosSBD] ADD  DEFAULT ((0)) FOR [ColorHumoId]
GO

ALTER TABLE [Lecturas].[HumosSBD] ADD  DEFAULT ((0)) FOR [TieneSBD]
GO

ALTER TABLE [Lecturas].[HumosSBD] ADD  DEFAULT ('') FOR [VinObd]
GO

ALTER TABLE [Lecturas].[HumosSBD] ADD  DEFAULT ('') FOR [CalId]
GO

ALTER TABLE [Lecturas].[HumosSBD] ADD  DEFAULT ('') FOR [CVN]
GO

ALTER TABLE [Lecturas].[HumosSBD] ADD  DEFAULT ('00000000-0000-0000-0000-000000000000') FOR [LectorSbdId]
GO

ALTER TABLE [Lecturas].[HumosSBD] ADD  DEFAULT ('') FOR [LectorSBD]
GO

ALTER TABLE [Lecturas].[HumosSBD] ADD  DEFAULT ('') FOR [NumeroSerieLector]
GO

ALTER TABLE [Lecturas].[HumosSBD] ADD  DEFAULT ('') FOR [FirmwareLector]
GO

ALTER TABLE [Lecturas].[HumosSBD] ADD  DEFAULT ('00000000-0000-0000-0000-000000000000') FOR [PID0900Id]
GO

ALTER TABLE [Lecturas].[HumosSBD] ADD  DEFAULT ('00000000-0000-0000-0000-000000000000') FOR [PID0100Id]
GO

ALTER TABLE [Lecturas].[HumosSBD] ADD  DEFAULT ('00000000-0000-0000-0000-000000000000') FOR [PID0120Id]
GO

ALTER TABLE [Lecturas].[HumosSBD] ADD  DEFAULT ('00000000-0000-0000-0000-000000000000') FOR [PID0140Id]
GO

ALTER TABLE [Lecturas].[HumosSBD] ADD  DEFAULT (getdate()) FOR [Fecha]
GO

ALTER TABLE [Lecturas].[HumosSBD] ADD  DEFAULT ((1)) FOR [Activo]
GO

ALTER TABLE [Lecturas].[HumosSBD]  WITH CHECK ADD  CONSTRAINT [FK_HumosSBD_ColorHumo] FOREIGN KEY([ColorHumoId])
REFERENCES [Catalogos].[HumosSBD] ([ColorHumoId])
GO

ALTER TABLE [Lecturas].[HumosSBD] CHECK CONSTRAINT [FK_HumosSBD_ColorHumo]
GO

ALTER TABLE [Lecturas].[HumosSBD]  WITH CHECK ADD  CONSTRAINT [FK_HumosSBD_PID0100] FOREIGN KEY([PID0100Id])
REFERENCES [Lecturas].[ObdPidsSoportados] ([ObdPidsSoportadosId])
GO

ALTER TABLE [Lecturas].[HumosSBD] CHECK CONSTRAINT [FK_HumosSBD_PID0100]
GO

ALTER TABLE [Lecturas].[HumosSBD]  WITH CHECK ADD  CONSTRAINT [FK_HumosSBD_PID0120] FOREIGN KEY([PID0120Id])
REFERENCES [Lecturas].[ObdPidsSoportados] ([ObdPidsSoportadosId])
GO

ALTER TABLE [Lecturas].[HumosSBD] CHECK CONSTRAINT [FK_HumosSBD_PID0120]
GO

ALTER TABLE [Lecturas].[HumosSBD]  WITH CHECK ADD  CONSTRAINT [FK_HumosSBD_PID0140] FOREIGN KEY([PID0140Id])
REFERENCES [Lecturas].[ObdPidsSoportados] ([ObdPidsSoportadosId])
GO

ALTER TABLE [Lecturas].[HumosSBD] CHECK CONSTRAINT [FK_HumosSBD_PID0140]
GO

ALTER TABLE [Lecturas].[HumosSBD]  WITH CHECK ADD  CONSTRAINT [FK_HumosSBD_PID0900] FOREIGN KEY([PID0900Id])
REFERENCES [Lecturas].[ObdPidsSoportados] ([ObdPidsSoportadosId])
GO

ALTER TABLE [Lecturas].[HumosSBD] CHECK CONSTRAINT [FK_HumosSBD_PID0900]
GO


