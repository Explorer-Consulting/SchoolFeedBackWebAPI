import DynamicQuestion from "@/components/feedback/DynamicQuestion";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader, CardTitle } from "@/components/ui/card";
import { Label } from "@/components/ui/label";
import { Select, SelectContent, SelectItem, SelectTrigger, SelectValue } from "@/components/ui/select";
import { useReviews } from "@/hooks/useReviews";
import { useStudentContextStore } from "@/hooks/useStudentContext";
import { Evaluation, EvaluationResponses, Question, QuestionID } from "@/models/StudentContext";
import { clearFilteredChildren, deleteHiddenAnswers, ensureInitialAnswers, getVisibleQuestions, isMulti, isNewCategory } from "@/utils/feedBackFormHelper";
import { toBackendPayload } from "@/utils/toBackendPayload";
import { useCallback, useEffect, useMemo, useState } from "react";
import { toast } from "sonner";

type FeedbackFormDynamicProps = {
    subjects: string[];
    teachersBySubject: Record<string, string[]>;
    evaluations: Evaluation[];
    onAfterChange: () => void;
}

export function FeedbackFormDynamic({
    subjects,
    teachersBySubject,
    evaluations,
    onAfterChange }: FeedbackFormDynamicProps) {

    const {
        performQuestionnaireUpdate,
        isPerformQuestionnaireUpdating,
        performQuestionnaireSubmit,
        isPerformQuestionnaireSubmit
    } = useReviews();

    const {
        selectedSubject: subject,
        setSelectedSubject: setSubject,
        selectedTeacher: teacher,
        setSelectedTeacher: setTeacher
    } = useStudentContextStore();

    const onSubjectChange = (s: string) => {
        setSubject(s);
        setTeacher(null);
    };

    const [answers, setAnswers] = useState<EvaluationResponses>({});
    const [invalidIds, setInvalidIds] = useState<Set<QuestionID>>(new Set());

    const teachersForSubject = useMemo(
        () => (subject ? (teachersBySubject[subject] ?? []) : []),
        [subject, teachersBySubject]
    );

    const currentEvaluation = useMemo(
        () =>
            evaluations?.find(
                (e) => e.subject === subject && e.teacher === teacher
            ),
        [evaluations, subject, teacher]
    );

    const visibleQuestions = useMemo(
        () => currentEvaluation ? getVisibleQuestions(currentEvaluation.questions, answers) : [],
        [currentEvaluation, answers]
    );

    const id = currentEvaluation?.id;

    function validateAll(questions: Question[], answers: EvaluationResponses): { msg: string | null; invalid: Set<QuestionID> } {
        const invalid = new Set<QuestionID>();
        let msg: string | null = null;

        for (let i = 0; i < questions.length; i++) {
            const q = questions[i];
            const ind = i + 1;
            const val = answers[q.id];

            let isInvalid = false;

            if (q.type === "MultipleChoice") {
                isInvalid = !Array.isArray(val) || val.length === 0;
            } else if (q.type === "OpenEnded") {
                const text = String(val ?? "").trim();
                isInvalid = text.length < 20;
            } else if (q.type === "Number") {
                const text = String(val ?? "").trim();
                isInvalid = text === "" || !Number.isFinite(Number(text));
            } 
            else {
                const text = String(val ?? "").trim();
                isInvalid = text === "";
            }

            if (isInvalid) {
                invalid.add(q.id);
                if (!msg) {
                    msg = q.type === "OpenEnded"
                        ? `A ${ind}. kérdésnél a válasz legyen legalább 20 karakter.`
                        : `Kérjük, válaszolj a(z) ${ind}. kérdésre.`;
                }
            }
        }
        return { msg, invalid };
    }

    useEffect(() => {
        if (!currentEvaluation) {
            setAnswers({} as EvaluationResponses);
            return;
        }
        setAnswers(ensureInitialAnswers(currentEvaluation.questions, currentEvaluation.responses));
    }, [currentEvaluation]);

    useEffect(() => {
        if (subjects.length > 0) {
            if (!subject || !subjects.includes(subject)) {
                setSubject(subjects[0]);
            }
        } else {
            setSubject(null);
        }
    }, [subjects, subject, setSubject]);

    useEffect(() => {
        if (subject) {
            const teachers = teachersBySubject[subject] ?? [];
            if (teachers.length > 0) {
                if (!teacher || !teachers.includes(teacher)) {
                    setTeacher(teachers[0]);
                }
            } else {
                setTeacher(null);
            }
        } else {
            setTeacher(null);
        }
    }, [subject, teachersBySubject, teacher, setTeacher]);

    const onSaveDraft = useCallback(() => {
        if (!id) return;

        if (!subject || !teacher) {
            toast.warning("Kérjük, válaszd ki a tantárgyat és a tanárt.");
            return;
        }

        const cleaned = deleteHiddenAnswers(currentEvaluation.questions, visibleQuestions, answers);
        const payload = toBackendPayload(cleaned);
        performQuestionnaireUpdate(
            { id, payload },
            {
                onSuccess: () => {
                    toast.success("Piszkozat sikeresen mentve!");
                    document.getElementById("topList")?.scrollIntoView({
                        behavior: "smooth",
                        block: "start"
                    });
                    onAfterChange();
                },
                onError: () => { toast.error("Hiba történt a piszkozat mentése közben!"); }
            }
        )
    }, [answers, currentEvaluation, id, onAfterChange, performQuestionnaireUpdate, subject, teacher, visibleQuestions]);

    useEffect(() => {
        const handleBeforeUnload = (e: BeforeUnloadEvent) => {
            onSaveDraft();
            e.preventDefault();
        };
        window.addEventListener("beforeunload", handleBeforeUnload);
        return () => {
            window.removeEventListener("beforeunload", handleBeforeUnload);
        };
    }, [onSaveDraft]);

    const onSubmit = () => {
        if (!id) return;

        const confirmed = window.confirm("Biztosan be szeretnéd küldeni a kérdőívet?");
        if (!confirmed) return;

        const { msg, invalid } = validateAll(visibleQuestions, answers);
        if (msg) {
            setInvalidIds(invalid);
            toast.error(msg);
            return;
        }

        const cleaned = deleteHiddenAnswers(currentEvaluation.questions, visibleQuestions, answers);
        const payload = toBackendPayload(cleaned);
        performQuestionnaireSubmit(
            { id, payload },
            {
                onSuccess: () => {
                    toast.success("Kérdőív beküldve!");
                    document.getElementById("topList")?.scrollIntoView({
                        behavior: "smooth",
                        block: "start"
                    });
                    setTeacher(null);
                    setSubject(null);
                    onAfterChange();
                },
                onError: () => { toast.error("Hiba történt a beküldés közben!"); }
            }
        )
    };

    return (
        <>
            {/* Subject & Teacher Selection */}
            <Card className="mb-6">
                <CardHeader>
                    <CardTitle>Oktatási visszajelzés</CardTitle>
                </CardHeader>
                <CardContent className="space-y-6">
                    <section className="grid gap-4 md:grid-cols-3">
                        <div className="space-y-2">
                            <Label htmlFor="subject">Tantárgy</Label>
                            <Select value={subject ?? ""} onValueChange={onSubjectChange}>
                                <SelectTrigger id="subject">
                                    <SelectValue placeholder="Válassz tantárgyat" />
                                </SelectTrigger>
                                <SelectContent>
                                    {subjects.map((s) => (
                                        <SelectItem key={s} value={s}>{s}</SelectItem>
                                    ))}
                                </SelectContent>
                            </Select>
                        </div>

                        <div className="space-y-2">
                            <Label htmlFor="teacher">Tanár</Label>
                            <Select value={teacher ?? ""} onValueChange={setTeacher} disabled={!subject}>
                                <SelectTrigger id="teacher">
                                    <SelectValue placeholder="Válassz tanárt" />
                                </SelectTrigger>
                                <SelectContent>
                                    {teachersForSubject.map((t) => (
                                        <SelectItem key={t} value={t}>{t}</SelectItem>
                                    ))}
                                </SelectContent>
                            </Select>
                        </div>
                    </section>
                </CardContent>
            </Card>

            {/* Questions */}
            {subject && teacher && (
                <Card className="mb-6">
                    <CardContent className="space-y-6">
                        {currentEvaluation ? (
                            <section className="space-y-4">
                                {(() => {
                                    const printedDescriptions = new Set<string>();

                                    return visibleQuestions.map((q, idx) => {
                                        const showCategory = isNewCategory(visibleQuestions, idx);

                                        const desc = (q.description ?? "").trim();
                                        const showDescription = !!desc && !printedDescriptions.has(desc);
                                        if (showDescription) printedDescriptions.add(desc);

                                        return (
                                            <div key={q.id} className="space-y-2">
                                                {showCategory && (
                                                    <div className="pt-2">
                                                        <h3 className="text-xl sm:text-2xl font-semibold">{q.category}</h3>
                                                    </div>
                                                )}

                                                <DynamicQuestion
                                                    q={q}
                                                    index={idx + 1}
                                                    value={answers[q.id] ?? (isMulti(q) ? [] : "")}
                                                    isInvalid={invalidIds.has(q.id)}
                                                    parentValue={q.parentQuestionId ? String(answers[q.parentQuestionId] ?? "") : undefined}
                                                    parentQuestion={
                                                        q.parentQuestionId
                                                            ? currentEvaluation.questions.find((item) => item.id === q.parentQuestionId)
                                                            : undefined
                                                    }
                                                    onChange={(val) => {
                                                        setAnswers((prev) => (clearFilteredChildren(
                                                            currentEvaluation?.questions ?? [],
                                                            q.id as QuestionID,
                                                            { ...prev, [q.id as QuestionID]: val }
                                                            )));
                                                        setInvalidIds((prev) => {
                                                            if (!prev.size || !prev.has(q.id)) return prev;
                                                            const next = new Set(prev);
                                                            next.delete(q.id as QuestionID);
                                                            return next;
                                                        });
                                                    }}
                                                    description={showDescription ? desc : undefined}
                                                />
                                            </div>
                                        );
                                    });
                                })()}
                            </section>
                        ) : (
                            <div className="text-muted-foreground">
                                Válassz tantárgyat és tanárt a kérdőív megjelenítéséhez.
                            </div>
                        )}

                        {/* Buttons */}
                        <div className="mt-4 sm:mt-6 flex flex-col sm:flex-row gap-3 sm:gap-4">
                            <Button
                                className="w-full sm:w-auto"
                                variant="secondary"
                                onClick={onSaveDraft}
                                disabled={isPerformQuestionnaireUpdating}
                            >
                                Piszkozat mentése
                            </Button>
                            <Button
                                className="w-full sm:w-auto"
                                variant="default"
                                onClick={onSubmit}
                                disabled={isPerformQuestionnaireSubmit}
                            >
                                Beküldés
                            </Button>
                        </div>
                    </CardContent>
                </Card>
            )}
        </>
    );
}
