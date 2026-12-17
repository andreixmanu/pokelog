using System.Buffers.Binary;
using System.IO;
using System.Text;
using PKHeX.Core;
using PokeLog.Services;
using Xunit;

namespace PokeLog.Tests;

public sealed class HeartGoldSaveServiceTests
{
    private readonly HeartGoldSaveService _service = new();

    [Fact]
    public void LoadSave_LoadsRawSavAndDeSmuMeDsv()
    {
        byte[] exported = CreateValidHgssSaveBytes();
        string tempDir = Path.Combine(Path.GetTempPath(), $"pokelog-tests-{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);

        try
        {
            string savPath = Path.Combine(tempDir, "heartgold.sav");
            string dsvPath = Path.Combine(tempDir, "heartgold.dsv");

            File.WriteAllBytes(savPath, exported);

            // DeSmuME .dsv appends a 122-byte (0x7A) footer ending with "|-DESMUME SAVE-|"
            byte[] dsvFooter = new byte[0x7A];
            Encoding.ASCII.GetBytes("|-DESMUME SAVE-|").CopyTo(dsvFooter, dsvFooter.Length - 16);
            byte[] dsvBytes = new byte[exported.Length + dsvFooter.Length];
            exported.CopyTo(dsvBytes, 0);
            dsvFooter.CopyTo(dsvBytes, exported.Length);
            File.WriteAllBytes(dsvPath, dsvBytes);

            var savAnalysis = _service.LoadSave(savPath);
            var dsvAnalysis = _service.LoadSave(dsvPath);

            foreach (var analysis in new[] { savAnalysis, dsvAnalysis })
            {
                Assert.Equal("Ethan", analysis.Snapshot.Trainer.Name);
                Assert.Equal("42424", analysis.Snapshot.Trainer.FormattedTrainerId);
                Assert.Equal(16, analysis.Snapshot.Trainer.TotalBadgeCount);
                Assert.Equal(105, analysis.Snapshot.BattleTowerSinglesMaxStreak);
                Assert.True(analysis.Report.ResultsById["star_hall_of_fame"].IsDone);
                Assert.True(analysis.Report.ResultsById["star_battle_tower_100"].IsDone);
                Assert.True(analysis.Report.ResultsById["bf_tower_gold"].IsDone);
            }
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }

    [Fact]
    public void LoadSave_ThrowsFileNotFound_WhenMissing()
    {
        string missing = Path.Combine(Path.GetTempPath(), $"missing-{Guid.NewGuid():N}.sav");
        Assert.Throws<FileNotFoundException>(() => _service.LoadSave(missing));
    }

    [Fact]
    public void LoadSave_ThrowsInvalidData_WhenUnrecognizedFormat()
    {
        string tempFile = Path.Combine(Path.GetTempPath(), $"invalid-{Guid.NewGuid():N}.sav");
        File.WriteAllBytes(tempFile, new byte[256]);
        try
        {
            Assert.Throws<InvalidDataException>(() => _service.LoadSave(tempFile));
        }
        finally
        {
            File.Delete(tempFile);
        }
    }

    private static byte[] CreateValidHgssSaveBytes()
    {
        byte[] raw = new byte[SaveUtil.SIZE_G4RAW];
        WriteHgssFooter(raw, 0x00000, 0xF628, 0, 2);
        WriteHgssFooter(raw, 0x0F700, 0x12310, 1, 2);
        WriteHgssFooter(raw, 0x40000, 0xF628, 0, 1);
        WriteHgssFooter(raw, 0x4F700, 0x12310, 1, 1);

        var sav = new SAV4HGSS(raw)
        {
            OT = "Ethan",
            TID16 = 42424,
            Version = GameVersion.HG,
            Badges = 0xFF,
            Badges16 = 0xFF,
        };
        sav.SetEventFlag(2404, true);
        sav.SetWork(253, 1);
        sav.SetWork(77, (ushort)BattleFrontierPrintStatus4.SecondReceived);
        BinaryPrimitives.WriteUInt16LittleEndian(sav.General[0x5264..], 105);

        return sav.Write().ToArray();
    }

    private static void WriteHgssFooter(byte[] buf, int blockStart, int blockSize, ushort blockId, uint counter)
    {
        int footer = blockStart + blockSize - 0x10;
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(footer + 0x00), counter);
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(footer + 0x04), (uint)blockSize);
        BinaryPrimitives.WriteUInt32LittleEndian(buf.AsSpan(footer + 0x08), SAV4.MAGIC_JAPAN_INTL);
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(footer + 0x0C), blockId);
        ushort crc = Checksums.CRC16_CCITT(buf.AsSpan(blockStart, blockSize - 0x10));
        BinaryPrimitives.WriteUInt16LittleEndian(buf.AsSpan(footer + 0x0E), crc);
    }
}
