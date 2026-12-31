USE [Sivev]
GO

/****** Objeto: Table [Lecturas].[ObdPidsSoportados] Fecha de script: 30/12/2026 03:02:40 p. m. ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO

CREATE TABLE Lecturas.ObdPidsSoportados(
	[ObdPidsSoportadosId] [uniqueidentifier] NOT NULL,
	[Comando] [char](4) NOT NULL,
	[Firma] [binary](4) NOT NULL,
	[Mascara]  AS (CONVERT([bigint],[Firma],0)),
	[Activo] [bit] NOT NULL,
 CONSTRAINT [PK_ObdPidsSoportados] PRIMARY KEY CLUSTERED 
(
	[ObdPidsSoportadosId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY],
 CONSTRAINT [UQ_ObdPidsSoportados] UNIQUE NONCLUSTERED 
(
	[Comando] ASC,
	[Firma] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [PRIMARY]
) ON [PRIMARY]
GO

ALTER TABLE [Lecturas].[ObdPidsSoportados] ADD  DEFAULT (newsequentialid()) FOR [ObdPidsSoportadosId]
GO

ALTER TABLE [Lecturas].[ObdPidsSoportados] ADD  DEFAULT ((1)) FOR [Activo]
GO


