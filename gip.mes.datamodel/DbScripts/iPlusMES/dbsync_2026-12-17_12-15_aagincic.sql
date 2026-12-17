IF COL_LENGTH(N'dbo.FacilityBooking', N'KeyOfExtSys') IS NULL
BEGIN
    ALTER TABLE [dbo].[FacilityBooking]
        ADD [KeyOfExtSys] [varchar](40) NULL;
END
GO
