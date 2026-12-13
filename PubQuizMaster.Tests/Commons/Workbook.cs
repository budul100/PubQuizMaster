using System.Globalization;
using ClosedXML.Excel;

namespace PubQuizMaster.Tests.Commons;

/// <summary>Builds the Excel file of the legacy import in memory.</summary>
public static class Workbook
{
    #region Public Methods

    /// <summary>Rows with date, title, description, rank, team and points, below a header row.</summary>
    public static MemoryStream Create(params object?[][] rows)
    {
        using var workbook = new XLWorkbook();
        var worksheet = workbook.AddWorksheet("Import");
        worksheet.Cell(1, 1).Value = "Date";

        for (var row = 0; row < rows.Length; row++)
        {
            for (var column = 0; column < rows[row].Length; column++)
            {
                worksheet.Cell(row + 2, column + 1).Value = XLCellValue.FromObject(
                    obj: rows[row][column],
                    provider: CultureInfo.InvariantCulture);
            }
        }

        var result = new MemoryStream();
        workbook.SaveAs(result);
        result.Position = 0;

        return result;
    }

    #endregion Public Methods
}
