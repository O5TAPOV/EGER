// Експорт відомості в .xlsx. exceljs важкий, тому вантажиться лише після натискання кнопки.

function columnTitle(column) {
  if (column.kind === "Лекція") return `Л${column.number}`;
  if (column.kind === "Лабораторна") return `ЛР${column.number}`;
  if (column.kind === "Практична") return `ПР${column.number}`;
  return column.code || `К${column.number}`;
}

function cellValue(cell) {
  if (!cell) return "";
  if (cell.absent) return "н";
  return cell.points ?? "";
}

function safeFileName(text) {
  return text.replace(/[\\/:*?"<>|]+/g, " ").replace(/\s+/g, " ").trim();
}

export async function exportRegister(register) {
  const { default: ExcelJS } = await import("exceljs");
  const book = new ExcelJS.Workbook();
  book.creator = "EGER";
  book.created = new Date();
  const sheet = book.addWorksheet("Відомість", { views: [{ state: "frozen", xSplit: 2, ySplit: 6 }] });

  const columns = [
    ...register.lectures.map((column) => ({ column, part: "lectures" })),
    ...register.works.map((column) => ({ column, part: "works" })),
    ...register.controls.map((column) => ({ column, part: "controls" })),
  ];
  const finalHeaders = ["Поточні", "Підсумок", "Перескладання", "Разом", "ECTS", "Оцінка"];
  const width = 2 + columns.length + finalHeaders.length;

  sheet.addRow([register.subjectTitle]);
  sheet.addRow([
    `Група ${register.group} · ${register.specialty}, ${register.degree} · семестр ${register.semester} · ${register.hours} год · ${register.controlForm}`,
  ]);
  sheet.addRow([`Поточний контроль: ${register.currentProfessor} · Підсумок: ${register.finalProfessor}`]);
  sheet.addRow([
    `Поріг зарахування ${register.passThreshold} · середнє ${register.classAverage ?? "—"} · боржників ${register.debtCount}` +
      (register.finalized ? " · журнал закрито" : ""),
  ]);
  sheet.addRow([]);
  for (let index = 1; index <= 4; index += 1) {
    sheet.mergeCells(index, 1, index, width);
  }
  sheet.getRow(1).font = { bold: true, size: 14 };

  const header = sheet.addRow([
    "№",
    "ПІБ студента",
    ...columns.map(({ column }) => {
      const title = columnTitle(column);
      return column.dateLabel ? `${title}\n${column.dateLabel}\nmax ${column.maxPoints}` : `${title}\nmax ${column.maxPoints}`;
    }),
    ...finalHeaders,
  ]);
  header.font = { bold: true };
  header.alignment = { wrapText: true, vertical: "middle", horizontal: "center" };
  header.height = 48;

  for (const row of register.rows) {
    const cells = columns.map(({ column, part }) => {
      const index = register[part].indexOf(column);
      return cellValue(row[part]?.[index]);
    });
    const added = sheet.addRow([
      row.number,
      row.fullName,
      ...cells,
      row.showScores ? row.currentPoints : "",
      row.hasFinal ? row.finalPoints : "",
      row.hasRetake ? `${row.retakePoints} (${row.retakeDate})` : "",
      row.showScores ? row.total : "",
      row.ects || "",
      row.nationalLabel || "",
    ]);
    added.alignment = { horizontal: "center" };
    added.getCell(2).alignment = { horizontal: "left" };
    if (row.debt) {
      added.eachCell((cell) => {
        cell.fill = { type: "pattern", pattern: "solid", fgColor: { argb: "FFFCE4E4" } };
      });
    }
  }

  sheet.getColumn(1).width = 5;
  sheet.getColumn(2).width = 36;
  for (let index = 3; index <= width; index += 1) {
    sheet.getColumn(index).width = index > 2 + columns.length ? 13 : 8;
  }
  const firstTableRow = 6;
  const lastTableRow = 6 + register.rows.length;
  for (let rowIndex = firstTableRow; rowIndex <= lastTableRow; rowIndex += 1) {
    for (let colIndex = 1; colIndex <= width; colIndex += 1) {
      sheet.getCell(rowIndex, colIndex).border = {
        top: { style: "thin" },
        left: { style: "thin" },
        bottom: { style: "thin" },
        right: { style: "thin" },
      };
    }
  }

  if ((register.legend || []).length > 0) {
    sheet.addRow([]);
    sheet.addRow(["Умовні позначення"]).font = { bold: true };
    for (const item of register.legend) {
      sheet.addRow([item.code, item.text]);
    }
  }

  const buffer = await book.xlsx.writeBuffer();
  const blob = new Blob([buffer], {
    type: "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
  });
  const url = URL.createObjectURL(blob);
  const link = document.createElement("a");
  link.href = url;
  link.download = `${safeFileName(`Відомість ${register.subjectTitle} ${register.group}`)}.xlsx`;
  document.body.appendChild(link);
  link.click();
  link.remove();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
