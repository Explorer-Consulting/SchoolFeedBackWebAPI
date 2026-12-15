import type { DropDownItem } from "@/models/StudentContext";
import * as XLSX from "xlsx";

export class ExcelValidationError extends Error {
  constructor(
    public readonly translationKey: string,
    public readonly values: Record<string, string> = {},
  ) {
    super(translationKey);
    this.name = "ExcelValidationError";
  }
}

function parseDropDownItems(
  cell: unknown,
  question: string,
  requireParent = false,
): DropDownItem[] {
  const text = String(cell ?? "").trim();

  if (!text) {
    throw new ExcelValidationError("excelErrors.noDropdownOptions", {
      question,
    });
  }

  const items = text.split(";").map((entry): DropDownItem => {
    let rest = entry;
    let parentId: string | undefined;

    if (requireParent) {
      const colonIndex = entry.indexOf(":");
      if (colonIndex === -1) {
        throw new ExcelValidationError("excelErrors.invalidFilteredItem", {
          entry,
          question,
        });
      }
      parentId = entry.slice(0, colonIndex).trim();
      rest = entry.slice(colonIndex + 1);
    }

    const separatorIndex = rest.indexOf("=");

    if (separatorIndex === -1) {
      throw new ExcelValidationError("excelErrors.invalidDropdownItem", {
        entry,
        question,
      });
    }

    const id = rest.slice(0, separatorIndex).trim();
    const label = rest.slice(separatorIndex + 1).trim();

    if (!id || !label) {
      throw new ExcelValidationError("excelErrors.missingItemFields", {
        question,
      });
    }

    return parentId ? { id, label, parentId } : { id, label };
  });

  const uniqueIds = new Set(items.map((item) => item.id));

  if (uniqueIds.size !== items.length) {
    throw new ExcelValidationError("excelErrors.duplicateItemId", { question });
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

        if (!templateSheet) {
          throw new ExcelValidationError(
            "excelErrors.missingQuestionnaireTemplate",
          );
        }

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
            throw new ExcelValidationError("excelErrors.invalidMaxSelections", {
              question: String(row.question ?? ""),
            });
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
            throw new ExcelValidationError(
              "excelErrors.missingParentQuestion",
              { question: String(row.question ?? "") },
            );
          }

          const rawAllowOther = String(row.allowOther ?? row.AllowOther ?? "")
            .trim()
            .toLowerCase();
          const allowOther = rawAllowOther === "true" || rawAllowOther === "1";

          if (allowOther && !isDropDown && !isFilteredDropDown) {
            throw new ExcelValidationError("excelErrors.invalidAllowOther", {
              question: String(row.question ?? ""),
            });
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
            throw new ExcelValidationError(
              "excelErrors.invalidParentQuestion",
              { question: String(child.question ?? "") },
            );
          }

          if (parent.allowOther && !child.allowOther) {
            throw new ExcelValidationError("excelErrors.childMustAllowOther", {
              parent: String(parent.question ?? ""),
              child: String(child.question ?? ""),
            });
          }
        });

        // --- teachers
        const teachersSheet = workbook.Sheets["teachers"];
        const rawTeachers = teachersSheet
          ? XLSX.utils.sheet_to_json<any>(teachersSheet)
          : [];
        const teachers = rawTeachers.map((row) => ({
          email: row.email,
          name: row.name,
        }));

        // --- questionnaireCreationParams
        const qcpSheet = workbook.Sheets["questionnaireCreationParams"];
        const rawQCP = qcpSheet
          ? XLSX.utils.sheet_to_json<any[]>(qcpSheet, { header: 1 })
          : [];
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

        const payload = {
          startDate,
          endDate,
          title,
          studentSets,
          questionnaireTemplate,
          teachers,
          questionnaireCreationParams,
        };

        resolve(payload);
      } catch (err) {
        reject(err);
      }
    };
    reader.readAsArrayBuffer(file);
  });
}
