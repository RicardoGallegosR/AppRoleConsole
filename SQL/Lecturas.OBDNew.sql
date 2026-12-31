USE [Sivev]
GO

/****** Objeto: Table [Lecturas].[OBDNew] Fecha de script: 30/12/2026 03:06:13 p. m. ******/
SET ANSI_NULLS ON
GO

SET QUOTED_IDENTIFIER ON
GO

CREATE TABLE Lecturas.OBDNew(
	[ObdId] [uniqueidentifier] ROWGUIDCOL  NOT NULL,
	[VerificacionId] [uniqueidentifier] NOT NULL,
	[VehiculoId] [varchar](17) NOT NULL,
	[VinFromObd] [bit] NOT NULL,
	[Conexion] [tinyint] NOT NULL,
	[ProtocoloObd] [varchar](50) NOT NULL,
	[Odometro] [bigint] NULL,
	[Intento] [tinyint] NOT NULL,
	[Mil] [bit] NOT NULL,
	[CCM] [decimal](5, 2) NULL,
	[NEV] [tinyint] NULL,
	[TR] [smallint] NULL,
	[Fallas] [tinyint] NOT NULL,
	[CodigoError] [varchar](300) NOT NULL,
	[CodigoErrorPendiente] [varchar](300) NOT NULL,
	[CodigoErrorPermanente] [varchar](300) NOT NULL,
	[Sdciic] [tinyint] NULL,
	[Secc] [tinyint] NULL,
	[Sc] [tinyint] NULL,
	[Sso] [tinyint] NULL,
	[Sci] [tinyint] NULL,
	[Sccc] [tinyint] NULL,
	[Se] [tinyint] NULL,
	[Ssa] [tinyint] NULL,
	[Sfaa] [tinyint] NULL,
	[Scso] [tinyint] NULL,
	[Srge] [tinyint] NULL,
	[Spsa] [tinyint] NULL,
	[Sge] [tinyint] NULL,
	[Schnm] [tinyint] NULL,
	[Sfp] [tinyint] NULL,
	[Sscrron] [tinyint] NULL,
	[STFT_B1] [decimal](5, 2) NULL,
	[LTFT_B1] [decimal](5, 2) NULL,
	[IAT] [smallint] NULL,
	[MAF] [decimal](8, 3) NULL,
	[TPS] [decimal](5, 2) NULL,
	[VoltsSwOff] [decimal](4, 1) NOT NULL,
	[VoltsSwOn] [decimal](4, 1) NOT NULL,
	[RpmOff] [smallint] NOT NULL,
	[RpmOn] [smallint] NOT NULL,
	[RpmCheck] [smallint] NOT NULL,
	[VelVeh] [smallint] NULL,
	[AvanceEnc] [decimal](5, 2) NULL,
	[Volt_O2] [decimal](5, 3) NULL,
	[Volt_O2_S2] [decimal](5, 3) NULL,
	[Tpo_Arranque] [int] NULL,
	[NivelComb] [decimal](5, 2) NULL,
	[Pres_Baro] [smallint] NULL,
	[Combustible0151Id] [tinyint] NULL,
	[Dist_MIL_On] [int] NULL,
	[Dist_Borrado_DTC] [int] NULL,
	[Tpo_MIL_On] [int] NULL,
	[Tpo_Borrado_DTC] [int] NULL,
	[Combustible0907Id] [tinyint] NULL,
	[Dir_ECU] [varchar](32) NULL,
	[ID_Calib] [varchar](32) NULL,
	[IDs_Adic] [varchar](64) NULL,
	[NumVerifCalib] [varchar](16) NULL,
	[intNumVerifCalib] [int] NULL,
	[Lista_CVN] [varchar](200) NULL,
	[Est_Mon_DTC_Borrado] [varchar](100) NULL,
	[MotorTipoId] [int] NULL,
	[Req_Emisiones] [tinyint] NULL,
	[PIDS_Sup_01_20] [varchar](300) NULL,
	[PIDS_Sup_21_40] [varchar](300) NULL,
	[PIDS_Sup_41_60] [varchar](300) NULL,
	[LeeMonitores] [bit] NOT NULL,
	[LeeDtc] [bit] NOT NULL,
	[LeeDtcPend] [bit] NOT NULL,
	[LeeDtcPerm] [bit] NOT NULL,
	[LeeVin] [bit] NOT NULL,
	[ResultadoObdId] [tinyint] NOT NULL,
	[CodigoProtocolo] [smallint] NOT NULL,
	[CalentamientosPostDTC] [int] NULL,
	[TpoMotor] [int] NULL,
	[Host] [varchar](4) NOT NULL,
	[Fecha] [datetime] NOT NULL,
	[Activo] [tinyint] NOT NULL,
	[VersionSoftware] [varchar](25) NULL,
	[Lambda] [decimal](5, 3) NOT NULL,
	[B2S1] [decimal](5, 3) NOT NULL,
	[B2S2] [decimal](5, 3) NOT NULL,
	[STFT_B2] [decimal](5, 2) NOT NULL,
	[LTFT_B2] [decimal](5, 2) NOT NULL,
	[EGT_B1S1] [smallint] NOT NULL,
	[EGT_B2S1] [smallint] NOT NULL,
	[EGT_B1S2] [smallint] NOT NULL,
	[EGT_B2S2] [smallint] NOT NULL,
	[MAP] [smallint] NOT NULL,
	[B1S1_V] [decimal](5, 3) NOT NULL,
	[B1S2_V] [decimal](5, 3) NOT NULL,
	[B2S1_V] [decimal](5, 3) NOT NULL,
	[B2S2_V] [decimal](5, 3) NOT NULL,
	[RelativeAcceleratorPedalPosition] [decimal](5, 2) NOT NULL,
	[AbsoluteLoadValue] [decimal](5, 2) NOT NULL,
	[AmbientAirTemperature] [smallint] NOT NULL,
	[EngineOilTemperature] [smallint] NOT NULL,
	[EngineCoolantTemperature] [smallint] NOT NULL,
	[IntakeAirTemperature] [smallint] NOT NULL,
	[TemperaturaMEM] [decimal](4, 1) NOT NULL,
	[PresionMEM] [decimal](4, 1) NOT NULL,
	[B1S1] [decimal](5, 3) NOT NULL,
	[B1S2] [decimal](5, 3) NOT NULL,
 CONSTRAINT [PK_ObdNew] PRIMARY KEY CLUSTERED 
(
	[ObdId] ASC
)WITH (PAD_INDEX = OFF, STATISTICS_NORECOMPUTE = OFF, IGNORE_DUP_KEY = OFF, ALLOW_ROW_LOCKS = ON, ALLOW_PAGE_LOCKS = ON) ON [Lecturas_Data]
) ON [Lecturas_Data]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_ObdId]  DEFAULT (newsequentialid()) FOR [ObdId]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_VerificacionId]  DEFAULT ('00000000-0000-0000-0000-000000000000') FOR [VerificacionId]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_VehiculoId]  DEFAULT ('DESCONOCIDO') FOR [VehiculoId]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_VinFromObd]  DEFAULT ((0)) FOR [VinFromObd]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Conexion]  DEFAULT ((0)) FOR [Conexion]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_ProtocoloObd]  DEFAULT ('DESCONOCIDO') FOR [ProtocoloObd]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Intento]  DEFAULT ((0)) FOR [Intento]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Mil]  DEFAULT ((0)) FOR [Mil]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Fallas]  DEFAULT ((0)) FOR [Fallas]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_CodigoError]  DEFAULT ('DESCONOCIDO') FOR [CodigoError]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_CodigoErrorPendiente]  DEFAULT ('DESCONOCIDO') FOR [CodigoErrorPendiente]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_CodigoErrorPermanente]  DEFAULT ('DESCONOCIDO') FOR [CodigoErrorPermanente]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Ms]  DEFAULT ((0)) FOR [Sdciic]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Mc]  DEFAULT ((0)) FOR [Secc]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Mcm]  DEFAULT ((0)) FOR [Sc]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_MsOx]  DEFAULT ((0)) FOR [Sso]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Ccm]  DEFAULT ((0)) FOR [Sci]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Mcc]  DEFAULT ((0)) FOR [Sccc]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Msec]  DEFAULT ((0)) FOR [Se]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Mas]  DEFAULT ((0)) FOR [Ssa]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Sfaa]  DEFAULT ((0)) FOR [Sfaa]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_McsO2]  DEFAULT ((0)) FOR [Scso]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_MsEGR]  DEFAULT ((0)) FOR [Srge]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_MSPSA]  DEFAULT ((0)) FOR [Spsa]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_MSGE]  DEFAULT ((0)) FOR [Sge]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Mschnm]  DEFAULT ((0)) FOR [Schnm]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Msfp]  DEFAULT ((0)) FOR [Sfp]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_MSscrron]  DEFAULT ((0)) FOR [Sscrron]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_VoltsSwOff]  DEFAULT ((0.0)) FOR [VoltsSwOff]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_VoltsSwOn]  DEFAULT ((0.0)) FOR [VoltsSwOn]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_RpmOff]  DEFAULT ((0)) FOR [RpmOff]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_RpmOff1]  DEFAULT ((0)) FOR [RpmOn]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_RpmCheck]  DEFAULT ((0)) FOR [RpmCheck]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Dir_ECU]  DEFAULT ('DESCONOCIDO') FOR [Dir_ECU]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_ID_Calib]  DEFAULT ('DESCONOCIDO') FOR [ID_Calib]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_IDs_Adic]  DEFAULT ('DESCONOCIDO') FOR [IDs_Adic]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_NumVerifCalib]  DEFAULT ('DESCONOCIDO') FOR [NumVerifCalib]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Lista_CVN]  DEFAULT ('DESCONOCIDO') FOR [Lista_CVN]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Est_Mon_DTC_Borrado]  DEFAULT ('DESCONOCIDO') FOR [Est_Mon_DTC_Borrado]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_PIDS_Sup_01_20]  DEFAULT ('DESCONOCIDO') FOR [PIDS_Sup_01_20]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_PIDS_Sup_21_40]  DEFAULT ('DESCONOCIDO') FOR [PIDS_Sup_21_40]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_PIDS_Sup_41_60]  DEFAULT ('DESCONOCIDO') FOR [PIDS_Sup_41_60]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_LeeMonitores]  DEFAULT ((0)) FOR [LeeMonitores]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_LeeDtc]  DEFAULT ((0)) FOR [LeeDtc]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_LeeDtcPend]  DEFAULT ((0)) FOR [LeeDtcPend]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_LeeDtcPerm]  DEFAULT ((0)) FOR [LeeDtcPerm]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_LeeVin]  DEFAULT ((0)) FOR [LeeVin]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_ResultadoObdId]  DEFAULT ((0)) FOR [ResultadoObdId]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_CodigoProtocolo]  DEFAULT ((0)) FOR [CodigoProtocolo]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Host]  DEFAULT ('0000') FOR [Host]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Fecha]  DEFAULT (getdate()) FOR [Fecha]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  CONSTRAINT [DF_ObdNew_Activo]  DEFAULT ((1)) FOR [Activo]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0.0)) FOR [Lambda]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0.0)) FOR [B2S1]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0.0)) FOR [B2S2]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0.0)) FOR [STFT_B2]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0.0)) FOR [LTFT_B2]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0)) FOR [EGT_B1S1]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0)) FOR [EGT_B2S1]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0)) FOR [EGT_B1S2]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0)) FOR [EGT_B2S2]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0)) FOR [MAP]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0.0)) FOR [B1S1_V]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0.0)) FOR [B1S2_V]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0.0)) FOR [B2S1_V]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0.0)) FOR [B2S2_V]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0)) FOR [RelativeAcceleratorPedalPosition]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0)) FOR [AbsoluteLoadValue]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0)) FOR [AmbientAirTemperature]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0)) FOR [EngineOilTemperature]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0)) FOR [EngineCoolantTemperature]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0)) FOR [IntakeAirTemperature]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0)) FOR [TemperaturaMEM]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0)) FOR [PresionMEM]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0)) FOR [B1S1]
GO

ALTER TABLE [Lecturas].[OBDNew] ADD  DEFAULT ((0)) FOR [B1S2]
GO


