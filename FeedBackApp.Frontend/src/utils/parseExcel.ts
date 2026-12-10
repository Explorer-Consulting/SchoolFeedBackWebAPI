import type {
  DropDownItem,
  QuestionnaireInterfaceLabels,
} from "@/models/StudentContext";
import * as XLSX from "xlsx";

const INTERFACE_LABELS_SHEET_NAME = "interfaceLabels";
const MAX_INTERFACE_LABEL_LENGTH = 200;

const INTERFACE_LABEL_KEYS = [
  "selectionHeading",
  "subjectLabel",
  "subjectPlaceholder",
  "teacherLabel",
  "teacherPlaceholder",
  "selectionHint",
  "selectionWarning",
] as const;

type InterfaceLabelKey = (typeof INTERFACE_LABEL_KEYS)[number];
const INTERFACE_LABEL_KEY_SET = new Set<string>(INTERFACE_LABEL_KEYS);

export function parseInterfaceLabels(
  workbook: XLSX.WorkBook,
): QuestionnaireInterfaceLabels | undefined {
  const sheet = workbook.Sheets[INTERFACE_LABELS_SHEET_NAME];
  if (!sheet) {
    return undefined;
  }

  const rows = XLSX.utils.sheet_to_json<unknown[]>(sheet, {
    header: 1,
    defval: "",
  });

  const headerRowIndex = rows.findIndex((row) =>
    row.some((cell) => String(cell ?? "").trim() !== ""),
  );

  if (headerRowIndex === -1) {
    return undefined;
  }

  const headerRow = rows[headerRowIndex].map((cell) =>
    String(cell ?? "")
      .trim()
      .toLowerCase(),
  );
  const keyColIndex = headerRow.indexOf("key");
  const valueColIndex = headerRow.indexOf("value");

  if (keyColIndex === -1 || valueColIndex === -1) {
    throw new Error(
      `The "${INTERFACE_LABELS_SHEET_NAME}" worksheet must contain "key" and "value" header columns.`,
    );
  }

  const labels: QuestionnaireInterfaceLabels = {};
  const seenKeys = new Set<string>();

  for (let i = headerRowIndex + 1; i < rows.length; i++) {
    const row = rows[i];
    const rawKey = String(row[keyColIndex] ?? "").trim();
    const rawValue = String(row[valueColIndex] ?? "").trim();

    if (!rawKey && !rawValue) {
      continue;
    }

    if (!rawKey) {
      throw new Error(
        `Missing key for value "${rawValue}" in row ${i + 1} of the "${INTERFACE_LABELS_SHEET_NAME}" worksheet.`,
      );
    }

    if (!INTERFACE_LABEL_KEY_SET.has(rawKey)) {
      throw new Error(
        `Unknown key "${rawKey}" in the "${INTERFACE_LABELS_SHEET_NAME}" worksheet. ` +
          `Supported keys: ${INTERFACE_LABEL_KEYS.join(", ")}.`,
      );
    }

    if (seenKeys.has(rawKey)) {
      throw new Error(
        `Duplicate key "${rawKey}" in the "${INTERFACE_LABELS_SHEET_NAME}" worksheet.`,
      );
    }
    seenKeys.add(rawKey);

    if (!rawValue) {
      continue;
    }

    if (rawValue.length > MAX_INTERFACE_LABEL_LENGTH) {
      throw new Error(
        `Interface label "${rawKey}" in the "${INTERFACE_LABELS_SHEET_NAME}" worksheet ` +
          `cannot exceed ${MAX_INTERFACE_LABEL_LENGTH} characters.`,
      );
    }

    labels[rawKey as InterfaceLabelKey] = rawValue;
  }

  return Object.keys(labels).length > 0 ? labels : undefined;
}

function parseDropDownItems(
  cell: unknown,
  question: string,
  requireParent = false,
): DropDownItem[] {
  const text = String(cell ?? "").trim();

  if (!text) {
    throw new Error(
      `A dropdown kérdéshez nincsenek lehetőségek: "${question}".`,
    );
  }

  const items = text.split(";").map((entry): DropDownItem => {
    let rest = entry;
    let parentId: string | undefined;

    if (requireParent) {
      const colonIndex = entry.indexOf(":");
      if (colonIndex === -1) {
        throw new Error(
          `Hibás szűrt dropdown elem: "${entry}" a(z) "${question}" kérdésnél. ` +
            `Elvárt formátum: szülőAzonosító:azonosító=felirat.`,
        );
      }
      parentId = entry.slice(0, colonIndex).trim();
      rest = entry.slice(colonIndex + 1);
    }

    const separatorIndex = rest.indexOf("=");

    if (separatorIndex === -1) {
      throw new Error(
        `Hibás dropdown elem: "${entry}" a(z) "${question}" kérdésnél. ` +
          `Elvárt formátum: azonosító=felirat.`,
      );
    }

    const id = rest.slice(0, separatorIndex).trim();
    const label = rest.slice(separatorIndex + 1).trim();

    if (!id || !label) {
      throw new Error(
        `A dropdown elem azonosítója és felirata is kötelező: "${question}".`,
      );
    }

    return parentId ? { id, label, parentId } : { id, label };
  });

  const uniqueIds = new Set(items.map((item) => item.id));

  if (uniqueIds.size !== items.length) {
    throw new Error(
      `Ismétlődő dropdown-azonosító a(z) "${question}" kérdésnél.`,
    );
  }

  return items;
}

export function parseExcel(
  file: File,
  startDate: string,
  endDate: string,
  title: string,
) {
  return new Promise((resolve, reject) => {
    const reader = new FileReader();
    reader.onload = (e) => {
      try {
        const data = new Uint8Array(e.target?.result as ArrayBuffer);
        const workbook = XLSX.read(data, { type: "array" });

        // --- StudentSets: every sheet that is not in the reserved array
        const reserved = [
          "questionnaireTemplate",
          "teachers",
          "questionnaireCreationParams",
          "sheetList",
          INTERFACE_LABELS_SHEET_NAME,
        ];
        const studentSets = workbook.SheetNames.filter(
          (name) => !reserved.includes(name),
        ).map((setId) => {
          const sheet = workbook.Sheets[setId];
          const rows = XLSX.utils.sheet_to_json<any>(sheet);
          return {
            setId,
            studentEmails: rows.map((row) => row.studentEmails),
          };
        });

        // --- questionnaireTemplate
        const templateSheet = workbook.Sheets["questionnaireTemplate"];
        const rawTemplate = XLSX.utils.sheet_to_json<any>(templateSheet);

        const questionnaireTemplate = rawTemplate.map((row) => {
          const isDropDown = row.type === "DropDown";
          const isFilteredDropDown = row.type === "FilteredDropDown";

          // answerOptions
          const answerOptions =
            !isDropDown && !isFilteredDropDown && row.answerOptions
              ? row.answerOptions.split(";").map((o: string) => o.trim())
              : undefined;

          const rawMaxSelections = String(row.maxSelections ?? "").trim();
          const maxSelections =
            rawMaxSelections === "" ? undefined : Number(rawMaxSelections);

          if (
            maxSelections !== undefined &&
            (row.type !== "MultipleChoice" ||
              !Number.isInteger(maxSelections) ||
              maxSelections < 1 ||
              maxSelections > (answerOptions?.length ?? 0))
          ) {
            throw new Error(
              `A(z) „${row.question}” kérdésnél a maxSelections csak MultipleChoice típushoz adható meg, ` +
                `és 1 és a válaszlehetőségek száma közötti egész számnak kell lennie.`,
            );
          }

          // dropDownItems
          const dropDownItems =
            isDropDown || isFilteredDropDown
              ? parseDropDownItems(
                  row.answerOptions,
                  String(row.question ?? ""),
                  isFilteredDropDown,
                )
              : undefined;

          const parentQuestionId =
            isFilteredDropDown && row.parentQuestion
              ? `q${Number(row.parentQuestion) - 1}`
              : undefined;

          if (isFilteredDropDown && !parentQuestionId) {
            throw new Error(
              `A szűrt dropdown kérdésnél kötelező a parentQuestion oszlop: "${row.question}".`,
            );
          }

          const rawAllowOther = String(row.allowOther ?? row.AllowOther ?? "")
            .trim()
            .toLowerCase();
          const allowOther = rawAllowOther === "true" || rawAllowOther === "1";

          if (allowOther && !isDropDown && !isFilteredDropDown) {
            throw new Error(
              `A(z) „${row.question}” kérdésnél az allowOther csak DropDown vagy FilteredDropDown típushoz adható meg.`,
            );
          }

          // dependency
          let dependency;
          if (row.dependency) {
            const match = row.dependency.match(/^(\d+)=\{(.*)\}$/);
            if (match) {
              dependency = {
                id: `q${match[1] - 1}`,
                answerConditions: match[2]
                  .split(";")
                  .map((o: string) => o.trim()),
              };
            }
          }

          return {
            question: row.question,
            type: row.type,
            category: row.category ? String(row.category) : "",
            ...(row.description
              ? { description: String(row.description) }
              : {}),
            ...(answerOptions ? { answerOptions } : {}),
            ...(maxSelections === undefined ? {} : { maxSelections }),
            ...(dropDownItems ? { dropDownItems } : {}),
            ...(allowOther ? { allowOther } : {}),
            ...(dependency ? { dependency } : {}),
            ...(parentQuestionId ? { parentQuestionId } : {}),
          };
        });

        questionnaireTemplate.forEach((child) => {
          if (child.type !== "FilteredDropDown" || !child.parentQuestionId)
            return;

          const parentIndex = Number(child.parentQuestionId.slice(1));
          const parent = questionnaireTemplate[parentIndex];

          if (
            !parent ||
            !["DropDown", "FilteredDropDown"].includes(parent.type)
          ) {
            throw new Error(
              `A(z) "${child.question}" szűrt dropdown szülője nem létező dropdown kérdés.`,
            );
          }

          if (parent.allowOther && !child.allowOther) {
            throw new Error(
              `A(z) "${parent.question}" kérdés engedi az Other választ, ezért a hozzá tartozó ` +
                `"${child.question}" FilteredDropDown kérdésnél is allowOther=true szükséges.`,
            );
          }
        });

        // --- teachers
        const teachersSheet = workbook.Sheets["teachers"];
        const rawTeachers = XLSX.utils.sheet_to_json<any>(teachersSheet);
        const teachers = rawTeachers.map((row) => ({
          email: row.email,
          name: row.name,
        }));

        // --- questionnaireCreationParams
        const qcpSheet = workbook.Sheets["questionnaireCreationParams"];
        const rawQCP = XLSX.utils.sheet_to_json<any[]>(qcpSheet, { header: 1 }); // minden sor tömbként

        const questionnaireCreationParams = rawQCP
          .slice(1)
          .filter((row) => {
            // in the first 2 cols. has to be a value
            return (
              (row[0] && row[0].toString().trim() !== "") ||
              (row[1] && row[1].toString().trim() !== "") ||
              row.slice(2).some((cell) => cell && cell.toString().trim() !== "")
            );
          })
          .map((row) => ({
            teacherEmail: row[0] || "",
            subjectName: row[1] || "",
            studentSetIds: row
              .slice(2)
              .filter((cell) => cell && cell.toString().trim() !== ""),
          }));

        // --- interfaceLabels (optional)
        const interfaceLabels = parseInterfaceLabels(workbook);

        const payload = {
          startDate,
          endDate,
          title,
          studentSets,
          questionnaireTemplate,
          teachers,
          questionnaireCreationParams,
          ...(interfaceLabels ? { interfaceLabels } : {}),
        };

        resolve(payload);
      } catch (err) {
        reject(err);
      }
    };
    reader.readAsArrayBuffer(file);
  });
}
