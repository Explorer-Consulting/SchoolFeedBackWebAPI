import type {
    StudentContext,
    Evaluation,
    EvaluationResponses,
    Question,
    QuestionID,
    QuestionType,
    DropDownItem,
    QuestionnaireInterfaceLabels
} from "@/models/StudentContext";

const type_map: Record<number, QuestionType> = {
    1: "LikertScaleOneToFive",
    2: "MultinomialSingleChoice",
    3: "MultinomialSingleChoiceOther",
    4: "MultipleChoice",
    5: "OpenEnded",
    6: "Number",
    7: "Date",
    8: "DropDown",
    9: "FilteredDropDown"
};

type RawDependency = {
    id: QuestionID;
    answerConditions: Array<number>;
}

type RawQuestion = {
    questionID: QuestionID;
    question: string;
    type: number;
    answerOptions: string[];
    maxSelections?: number | null;
    dropDownItems?: DropDownItem[],
    allowOther?: boolean;
    dependency?: RawDependency;
    answer: string;
    category: string;
    description?: string;
    parentQuestionId?: QuestionID;
};

type RawTeacher = {
    name: string;
    id: string;
    questions: RawQuestion[];
};

type RawSubject = {
    name: string;
    teachers: RawTeacher[];
};

type RawInterfaceLabels = {
    selectionHeading?: string | null;
    subjectLabel?: string | null;
    subjectPlaceholder?: string | null;
    teacherLabel?: string | null;
    teacherPlaceholder?: string | null;
    selectionHint?: string | null;
    selectionWarning?: string | null;
};

type RawPayload = {
    class: string;
    subjects: RawSubject[];
    interfaceLabels?: RawInterfaceLabels | null;
};

function normalizeLabel(value: unknown): string | undefined {
    if (typeof value !== "string") return undefined;
    const trimmed = value.trim();
    return trimmed.length > 0 ? trimmed : undefined;
}

function toInterfaceLabels(raw?: RawInterfaceLabels | null): QuestionnaireInterfaceLabels | undefined {
    if (!raw) return undefined;

    const labels: QuestionnaireInterfaceLabels = {
        selectionHeading: normalizeLabel(raw.selectionHeading),
        subjectLabel: normalizeLabel(raw.subjectLabel),
        subjectPlaceholder: normalizeLabel(raw.subjectPlaceholder),
        teacherLabel: normalizeLabel(raw.teacherLabel),
        teacherPlaceholder: normalizeLabel(raw.teacherPlaceholder),
        selectionHint: normalizeLabel(raw.selectionHint),
        selectionWarning: normalizeLabel(raw.selectionWarning),
    };

    const hasAny = Object.values(labels).some((v) => v !== undefined);
    return hasAny ? labels : undefined;
}

export function toStudentContext(raw: RawPayload): StudentContext {
    const evaluations: Evaluation[] = [];

    const subjectToTeachers = new Map<string, Set<string>>();

    const subjectList: RawSubject[] = Array.isArray(raw?.subjects) ? raw.subjects : [];

    for (const subj of subjectList) {
        const subjectName = typeof subj?.name === "string" ? subj.name : "";
        if (!subjectName) continue;

        const teacherSet = subjectToTeachers.get(subjectName) ?? new Set<string>();
        const teacherList: RawTeacher[] = Array.isArray(subj?.teachers) ? subj.teachers : [];

        for (const t of teacherList) {
            const teacherName = typeof t?.name === "string" ? t.name : "";
            if (!teacherName) continue;

            teacherSet.add(teacherName);

            const rawQs: RawQuestion[] = Array.isArray(t?.questions) ? t.questions : [];

            const questions: Question[] = [];
            const responses: EvaluationResponses = {};

            rawQs.forEach((rq) => {
                const id = rq?.questionID;
                const tpe = type_map[rq?.type as number];
                const dependency = rq?.dependency
                    ? {
                        id: rq.dependency.id,
                        answerConditions: (rq.dependency.answerConditions ?? []).map(String),
                    }
                    : undefined;

                const text = typeof rq?.question === "string" ? rq.question : "";
                const category = typeof rq?.category === "string" ? rq.category : "";
                const description =typeof rq?.description === "string" ? rq.description : "";

                if (!id || !tpe || !text) return;

                questions.push({
                    id,
                    text,
                    type: tpe,
                    maxSelections: rq.maxSelections ?? undefined,
                    options:
                        tpe === "MultinomialSingleChoice" ||
                            tpe === "MultinomialSingleChoiceOther" ||
                            tpe === "MultipleChoice"
                            ? (Array.isArray(rq?.answerOptions) ? rq.answerOptions : [])
                            : undefined,
                    dropDownItems:
                        tpe === "DropDown" || tpe === "FilteredDropDown"
                         ? (Array.isArray(rq.dropDownItems) ? rq.dropDownItems : [])
                         : undefined,
                    allowOther:
                        tpe === "DropDown" || tpe === "FilteredDropDown"
                            ? Boolean(rq.allowOther)
                            : undefined,
                    parentQuestionId: tpe === "FilteredDropDown" ? rq.parentQuestionId : undefined,
                    dependency,
                    category,
                    description
                });

                const ansRaw = typeof rq?.answer === "string" ? rq.answer : "";
                responses[id] =
                    tpe === "MultipleChoice"
                        ? (ansRaw ? ansRaw.split("-").filter(Boolean) : [])
                        : ansRaw;
            });

            evaluations.push({
                id: String(t?.id ?? ""),
                subject: subjectName,
                teacher: teacherName,
                questions,
                responses,
            });
        }

        if (teacherSet.size > 0) {
            subjectToTeachers.set(subjectName, teacherSet);
        }
    }

    const subjects = Array.from(subjectToTeachers.keys());
    const teachersBySubject = Object.fromEntries(
        Array.from(subjectToTeachers.entries()).map(([subj, set]) => [subj, Array.from(set)])
    );

    const interfaceLabels = toInterfaceLabels(raw?.interfaceLabels);

    return {
        class: String(raw?.class ?? ""),
        subjects,
        teachersBySubject,
        evaluations,
        ...(interfaceLabels ? { interfaceLabels } : {}),
    };
}
