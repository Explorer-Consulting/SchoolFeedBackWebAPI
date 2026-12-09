import {
  approveSuggestion,
  getPendingSuggestions,
  GetQuestionnaireTemplatePreview,
  mapSuggestion,
  type SuggestionGroup,
} from "@/api/ReviewApi";
import DropDownQuestion from "@/components/feedback/questions/DropDown";
import { Button } from "@/components/ui/button";
import { Card, CardContent, CardHeader } from "@/components/ui/card";
import { Checkbox } from "@/components/ui/checkbox";
import {
  Collapsible,
  CollapsibleContent,
  CollapsibleTrigger,
} from "@/components/ui/collapsible";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import { RadioGroup, RadioGroupItem } from "@/components/ui/radio-group";
import { LanguageSwitcher } from "@/components/ui/language-switcher";
import { useAuthStore } from "@/hooks/useAuth";
import type { QuestionID } from "@/models/StudentContext";
import { useQuery } from "@tanstack/react-query";
import axios from "axios";
import { ArrowLeft, ChevronDown, LockKeyhole } from "lucide-react";
import { useState } from "react";
import { useTranslation } from "react-i18next";
import { Link, Navigate, useSearchParams } from "react-router-dom";
import { toast } from "sonner";

type TemplatePreview = {
  questionTemplates: {
    id: string;
    question: string;
    parentQuestionId: string | null;
    dropDownItems: {
      id: string;
      label: string;
      parentId: string | null;
    }[];
  }[];
};

function getGroupKey(surveyId: string, group: SuggestionGroup) {
  return JSON.stringify([
    surveyId,
    group.questionId,
    group.parentItemId,
    group.normalizedKey,
  ]);
}

type TemplateQuestion = TemplatePreview["questionTemplates"][number];

type SuggestionBranch = {
  key: string;
  label: string;
  proposal?: SuggestionGroup;
  children: SuggestionGroup[];
  unresolved?: boolean;
};

function normalizeGroup(text: string) {
  return text.trim().replace(/\s+/g, " ").normalize("NFC").toLowerCase();
}

function buildBranches(
  parentQuestion: TemplateQuestion,
  childQuestions: TemplateQuestion[],
  suggestions: SuggestionGroup[],
  unknownParentLabel: string,
): SuggestionBranch[] {
  const parentProposals = suggestions.filter(
    (group) => group.questionId === parentQuestion.id,
  );
  const childIds = new Set(childQuestions.map((question) => question.id));
  const childProposals = suggestions.filter((group) =>
    childIds.has(group.questionId),
  );

  const assigned = new Set<SuggestionGroup>();

  const pendingBranches = parentProposals.map((proposal) => {
    const matchingChildren = childProposals.filter(
      (child) =>
        !parentQuestion.dropDownItems.some(
          (item) => item.id === child.parentItemId,
        ) &&
        normalizeGroup(child.parentItemId ?? "") === proposal.normalizedKey,
    );

    matchingChildren.forEach((child) => assigned.add(child));

    const mergedChildren = new Map<string, SuggestionGroup>();

    for (const child of matchingChildren) {
      const key = JSON.stringify([child.questionId, child.normalizedKey]);
      const existing = mergedChildren.get(key);

      if (existing) {
        existing.count += child.count;
        existing.aliases = [
          ...new Set([...existing.aliases, ...child.aliases]),
        ];
      } else {
        mergedChildren.set(key, { ...child });
      }
    }

    const children = [...mergedChildren.values()];

    return {
      key: `proposal:${proposal.normalizedKey}`,
      label: proposal.displayText,
      proposal,
      children,
    };
  });

  const existingBranches = parentQuestion.dropDownItems
    .map((item) => {
      const children = childProposals.filter(
        (child) => child.parentItemId === item.id,
      );
      children.forEach((child) => assigned.add(child));

      return {
        key: `item:${item.id}`,
        label: item.label,
        children,
      };
    })
    .filter((branch) => branch.children.length > 0);

  const unresolvedGroups = new Map<string, SuggestionGroup[]>();

  for (const child of childProposals.filter((group) => !assigned.has(group))) {
    const parentId = child.parentItemId ?? "";
    const items = unresolvedGroups.get(parentId) ?? [];
    items.push(child);
    unresolvedGroups.set(parentId, items);
  }

  const unresolvedBranches = Array.from(
    unresolvedGroups,
    ([parentId, children]) => ({
      key: `unresolved:${parentId}`,
      label: parentId || unknownParentLabel,
      children,
      unresolved: true,
    }),
  );

  return [...pendingBranches, ...existingBranches, ...unresolvedBranches];
}

export default function AdminSuggestions() {
  const { t } = useTranslation();
  const user = useAuthStore((state) => state.user);

  const [searchParams] = useSearchParams();
  const surveyId = searchParams.get("surveyId") ?? "";

  const suggestionsQuery = useQuery({
    queryKey: ["pendingSuggestions", surveyId],
    queryFn: () => getPendingSuggestions(surveyId),
    enabled: user?.role === "Admin" && surveyId !== "",
  });

  const [selectedKeys, setSelectedKeys] = useState<string[]>([]);
  const [officialName, setOfficialName] = useState("");
  const [reviewMode, setReviewMode] = useState<"existing" | "new">("new");
  const [targetItemId, setTargetItemId] = useState("");
  const [isReviewing, setIsReviewing] = useState(false);

  const selectedGroups = (suggestionsQuery.data ?? []).filter((group) =>
    selectedKeys.includes(getGroupKey(surveyId, group)),
  );

  const selectedSubmissionCount = selectedGroups.reduce(
    (total, group) => total + group.count,
    0,
  );

  const firstSelectedGroup = selectedGroups[0];

  const templateQuery = useQuery<TemplatePreview>({
    queryKey: ["suggestionTemplate", surveyId],
    queryFn: () => GetQuestionnaireTemplatePreview(surveyId),
    enabled: user?.role === "Admin" && !!surveyId,
  });

  const templates = templateQuery.data?.questionTemplates ?? [];
  const allSuggestions = suggestionsQuery.data ?? [];

  const questionTrees = templates
    .filter((question) => !question.parentQuestionId)
    .map((question) => ({
      question,
      branches: buildBranches(
        question,
        templates.filter(
          (candidate) => candidate.parentQuestionId === question.id,
        ),
        allSuggestions,
        t("suggestions.unknownParent"),
      ),
    }))
    .filter((entry) => entry.branches.length > 0);

  const availableItems =
    templateQuery.data?.questionTemplates
      .find((question) => question.id === firstSelectedGroup?.questionId)
      ?.dropDownItems.filter(
        (item) =>
          (item.parentId ?? null) ===
          (firstSelectedGroup?.parentItemId ?? null),
      ) ?? [];

  const matchingExistingItem =
    reviewMode === "new" && officialName.trim()
      ? availableItems.find(
          (item) => normalizeGroup(item.label) === normalizeGroup(officialName),
        )
      : undefined;

  const hasApprovedParent = (group: SuggestionGroup) => {
    const templates = templateQuery.data?.questionTemplates;
    if (!templates) return false;

    const question = templates.find((q) => q.id === group.questionId);
    if (!question) return false;

    if (!question.parentQuestionId) return true;

    const parentQuestion = templates.find(
      (q) => q.id === question.parentQuestionId,
    );

    return (
      parentQuestion?.dropDownItems.some(
        (item) => item.id === group.parentItemId,
      ) ?? false
    );
  };

  const canSelectTogether = (group: SuggestionGroup) =>
    hasApprovedParent(group) &&
    (!firstSelectedGroup ||
      (group.questionId === firstSelectedGroup.questionId &&
        group.parentItemId === firstSelectedGroup.parentItemId));

  const toggleGroup = (key: string) => {
    setSelectedKeys((previous) =>
      previous.includes(key)
        ? previous.filter((selectedKey) => selectedKey !== key)
        : [...previous, key],
    );
  };

  const handleApprove = async () => {
    const groups = [...selectedGroups];
    const label = officialName.trim();

    if (
      groups.length === 0 ||
      groups.some((group) => !hasApprovedParent(group)) ||
      isReviewing ||
      (reviewMode === "new" && (!label || !!matchingExistingItem)) ||
      (reviewMode === "existing" &&
        !availableItems.some((item) => item.id === targetItemId))
    ) {
      return;
    }

    setIsReviewing(true);
    let completed = 0;

    try {
      let itemId = targetItemId;

      if (reviewMode === "new") {
        const result = await approveSuggestion(surveyId, groups[0], label);
        completed = 1;

        if (!result.itemId) {
          throw new Error("The new item ID is missing from the response.");
        }

        itemId = result.itemId;
      }

      for (const group of groups.slice(completed)) {
        await mapSuggestion(surveyId, group, itemId);
        completed += 1;
      }

      toast.success(t("suggestions.approvedSuccess", { count: completed }));
      setOfficialName("");
      setTargetItemId("");
    } catch (error) {
      console.error("Suggestion review failed:", error);
      const apiMessage = axios.isAxiosError<{ message?: string }>(error)
        ? error.response?.data?.message
        : undefined;
      toast.error(
        completed > 0
          ? t("suggestions.partialApproveError", { count: completed })
          : (apiMessage ?? t("suggestions.approveFailed")),
      );
    } finally {
      setSelectedKeys([]);
      await Promise.allSettled([
        suggestionsQuery.refetch(),
        templateQuery.refetch(),
      ]);
      setIsReviewing(false);
    }
  };

  if (!user) {
    return <Navigate to="/" replace />;
  }

  if (user.role !== "Admin") {
    return <Navigate to="/no-access" replace />;
  }

  return (
    <main className="container mx-auto max-w-6xl space-y-6 px-4 py-8">
      <div className="flex flex-wrap items-center justify-between gap-4">
        <Link
          to="/dashboard/admin"
          className="inline-flex items-center gap-2 text-sm text-muted-foreground hover:text-foreground"
        >
          <ArrowLeft className="h-4 w-4" aria-hidden="true" />
          {t("suggestions.backToDashboard")}
        </Link>
        <LanguageSwitcher />
      </div>

      <h1 className="text-3xl font-bold tracking-tight">{t("suggestions.pageTitle")}</h1>

      <div className="grid gap-4 md:grid-cols-2">
        <Card>
          <CardHeader>
            <h2 className="text-xl font-semibold">{t("suggestions.submittedTitle")}</h2>
          </CardHeader>

          <CardContent>
            {!surveyId ? (
              <p className="text-sm text-muted-foreground">
                {t("suggestions.noSurveySelected")}
              </p>
            ) : suggestionsQuery.isError ? (
              <div role="alert" className="space-y-2">
                <p>{t("suggestions.loadError")}</p>
                <Button
                  type="button"
                  variant="outline"
                  onClick={() => suggestionsQuery.refetch()}
                >
                  {t("suggestions.retry")}
                </Button>
              </div>
            ) : !suggestionsQuery.data ? (
              <p className="text-sm text-muted-foreground">
                {t("suggestions.loading")}
              </p>
            ) : suggestionsQuery.data.length === 0 ? (
              <p className="text-sm text-muted-foreground">
                {t("suggestions.empty")}
              </p>
            ) : templateQuery.isError ? (
              <p role="alert" className="text-sm text-destructive">
                {t("suggestions.loadRelationsError")}
              </p>
            ) : !templateQuery.data ? (
              <p className="text-sm text-muted-foreground">
                {t("suggestions.loadingQuestions")}
              </p>
            ) : (
              <div className="space-y-3">
                {questionTrees.map(({ question, branches }, questionIndex) => {
                  const proposalCount = branches.reduce(
                    (sum, branch) =>
                      sum + (branch.proposal ? 1 : 0) + branch.children.length,
                    0,
                  );

                  return (
                    <Collapsible
                      key={question.id}
                      defaultOpen={questionIndex === 0}
                      className="overflow-hidden rounded-lg border"
                    >
                      <CollapsibleTrigger asChild>
                        <button
                          type="button"
                          className="flex w-full items-center gap-3 bg-slate-50 px-4 py-4 text-left font-semibold hover:bg-slate-100 [&[data-state=open]>svg]:rotate-180"
                        >
                          <ChevronDown
                            className="h-5 w-5 shrink-0 transition-transform"
                            aria-hidden="true"
                          />
                          <span className="min-w-0 flex-1">
                            {question.question}
                          </span>
                          <span className="shrink-0 text-xs font-normal text-muted-foreground">
                            {t("suggestions.proposalCount", { count: proposalCount })}
                          </span>
                        </button>
                      </CollapsibleTrigger>

                      <CollapsibleContent className="divide-y">
                        {branches.map((branch) => {
                          const parent = branch.proposal;
                          const parentKey = parent
                            ? getGroupKey(surveyId, parent)
                            : "";
                          const childBlocked = !!parent || !!branch.unresolved;

                          return (
                            <Collapsible
                              key={branch.key}
                              defaultOpen={branch.children.some(
                                hasApprovedParent,
                              )}
                            >
                              <div className="flex items-start gap-3 px-4 py-4">
                                {parent ? (
                                  <Checkbox
                                    className="mt-1"
                                    aria-label={t("suggestions.selectSuggestionAria", { label: branch.label })}
                                    checked={selectedKeys.includes(parentKey)}
                                    disabled={
                                      isReviewing || !canSelectTogether(parent)
                                    }
                                    onCheckedChange={() =>
                                      toggleGroup(parentKey)
                                    }
                                  />
                                ) : (
                                  <span
                                    className="w-4 shrink-0"
                                    aria-hidden="true"
                                  />
                                )}

                                <div className="min-w-0 flex-1">
                                  <div className="flex flex-wrap items-center gap-2">
                                    <span className="font-semibold">
                                      {branch.label}
                                    </span>
                                    <span className="rounded-full bg-muted px-2 py-0.5 text-xs text-muted-foreground">
                                      {parent
                                        ? t("suggestions.pendingBadge")
                                        : branch.unresolved
                                          ? t("suggestions.unresolvedBadge")
                                          : t("suggestions.existingBadge")}
                                    </span>
                                  </div>

                                  {parent && (
                                    <p className="mt-1 text-xs text-muted-foreground">
                                      {t("suggestions.submittedBy", { aliases: parent.aliases.join(" · ") })}
                                    </p>
                                  )}
                                </div>

                                {parent && (
                                  <span className="shrink-0 text-xs text-muted-foreground">
                                    {t("suggestions.submissionCount", { count: parent.count })}
                                  </span>
                                )}

                                {branch.children.length > 0 && (
                                  <CollapsibleTrigger asChild>
                                    <button
                                      type="button"
                                      className="rounded p-1 hover:bg-muted [&[data-state=open]>svg]:rotate-180"
                                      aria-label={t("suggestions.relatedSuggestionsAria", { label: branch.label })}
                                    >
                                      <ChevronDown
                                        className="h-5 w-5 transition-transform"
                                        aria-hidden="true"
                                      />
                                    </button>
                                  </CollapsibleTrigger>
                                )}
                              </div>

                              {branch.children.length > 0 && (
                                <CollapsibleContent className="pb-4 pl-8 pr-4">
                                  <div className="space-y-4 border-l-2 border-slate-200 pl-5">
                                    {childBlocked && (
                                      <p className="text-xs text-muted-foreground">
                                        {parent
                                          ? t("suggestions.blockedAfterParent")
                                          : t("suggestions.parentNotInOfficialList")}
                                      </p>
                                    )}

                                    {Array.from(
                                      new Set(
                                        branch.children.map(
                                          (child) => child.questionId,
                                        ),
                                      ),
                                    ).map((childQuestionId) => {
                                      const children = branch.children.filter(
                                        (child) =>
                                          child.questionId === childQuestionId,
                                      );

                                      return (
                                        <section
                                          key={childQuestionId}
                                          className="space-y-2"
                                        >
                                          <h3 className="text-sm font-medium">
                                            {children[0].questionText}
                                          </h3>

                                          <div className="divide-y rounded-md border">
                                            {children.map((child) => {
                                              const key = getGroupKey(
                                                surveyId,
                                                child,
                                              );

                                              return (
                                                <div
                                                  key={key}
                                                  className="flex items-start gap-3 px-3 py-3"
                                                >
                                                  {childBlocked ? (
                                                    <LockKeyhole
                                                      className="mt-0.5 h-4 w-4 shrink-0 text-muted-foreground"
                                                      aria-label={t("suggestions.notSelectableYetAria")}
                                                    />
                                                  ) : (
                                                    <Checkbox
                                                      className="mt-0.5"
                                                      aria-label={t("suggestions.selectSuggestionAria", { label: child.displayText })}
                                                      checked={selectedKeys.includes(
                                                        key,
                                                      )}
                                                      disabled={
                                                        isReviewing ||
                                                        !canSelectTogether(
                                                          child,
                                                        )
                                                      }
                                                      onCheckedChange={() =>
                                                        toggleGroup(key)
                                                      }
                                                    />
                                                  )}

                                                  <div className="min-w-0 flex-1">
                                                    <p className="font-medium">
                                                      {child.displayText}
                                                    </p>
                                                    <p className="text-xs text-muted-foreground">
                                                      {t("suggestions.submittedBy", {
                                                        aliases: child.aliases.join(" · "),
                                                      })}
                                                    </p>
                                                  </div>

                                                  <span className="shrink-0 text-xs text-muted-foreground">
                                                    {t("suggestions.submissionCount", { count: child.count })}
                                                  </span>
                                                </div>
                                              );
                                            })}
                                          </div>
                                        </section>
                                      );
                                    })}
                                  </div>
                                </CollapsibleContent>
                              )}
                            </Collapsible>
                          );
                        })}
                      </CollapsibleContent>
                    </Collapsible>
                  );
                })}
              </div>
            )}
          </CardContent>
        </Card>

        <Card>
          <CardHeader>
            <h2 className="text-xl font-semibold">
              {t("suggestions.reviewTitle")}
            </h2>
          </CardHeader>
          <CardContent>
            <p aria-live="polite" className="text-sm text-muted-foreground">
              {selectedGroups.length === 0
                ? t("suggestions.selectHint")
                : t("suggestions.selectionSummary", {
                    count: selectedGroups.length,
                    submissions: selectedSubmissionCount,
                  })}
            </p>
            {selectedGroups.length > 0 && (
              <RadioGroup
                value={reviewMode}
                disabled={isReviewing}
                onValueChange={(mode: "existing" | "new") => {
                  setReviewMode(mode);
                  setTargetItemId("");
                }}
                className="mt-6 space-y-4"
              >
                <div className="space-y-2">
                  <div className="flex items-center gap-2">
                    <RadioGroupItem value="existing" id="review-existing" />
                    <Label htmlFor="review-existing">
                      {t("suggestions.mapToExisting")}
                    </Label>
                  </div>

                  {reviewMode === "existing" && (
                    <div className="pl-6">
                      {templateQuery.isError ? (
                        <p role="alert" className="text-sm text-destructive">
                          {t("suggestions.loadItemsError")}
                        </p>
                      ) : templateQuery.isLoading ? (
                        <p className="text-sm text-muted-foreground">
                          {t("suggestions.loadingItems")}
                        </p>
                      ) : availableItems.length === 0 ? (
                        <p className="text-sm text-muted-foreground">
                          {t("suggestions.noSelectableItems")}
                        </p>
                      ) : (
                        <DropDownQuestion
                          readOnly={isReviewing}
                          q={{
                            id: firstSelectedGroup.questionId as QuestionID,
                            text: t("suggestions.existingItemLabel"),
                            type: "DropDown",
                            category: "",
                            allowOther: false,
                            dropDownItems: availableItems.map((item) => ({
                              id: item.id,
                              label: item.label,
                              parentId: item.parentId ?? undefined,
                            })),
                          }}
                          index={0}
                          value={
                            availableItems.some(
                              (item) => item.id === targetItemId,
                            )
                              ? targetItemId
                              : ""
                          }
                          onChange={(value) => setTargetItemId(String(value))}
                          showQuestionLabel={false}
                          placeholder={t("suggestions.selectFromListPlaceholder")}
                          searchPlaceholder={t("suggestions.searchItemsPlaceholder")}
                          emptyPlaceholder={t("suggestions.noItemsPlaceholder")}
                        />
                      )}
                    </div>
                  )}
                </div>

                <div className="space-y-2">
                  <div className="flex items-center gap-2">
                    <RadioGroupItem value="new" id="review-new" />
                    <Label htmlFor="review-new">{t("suggestions.createNewItem")}</Label>
                  </div>

                  {reviewMode === "new" && (
                    <div className="space-y-2 pl-6">
                      <Label htmlFor="official-name">{t("suggestions.officialNameLabel")}</Label>
                      <Input
                        id="official-name"
                        disabled={isReviewing}
                        value={officialName}
                        onChange={(event) =>
                          setOfficialName(event.target.value)
                        }
                        placeholder={t("suggestions.officialNamePlaceholder")}
                      />
                      {matchingExistingItem && (
                        <div className="space-y-2 text-sm">
                          <p role="status" className="text-muted-foreground">
                            {t("suggestions.alreadyExistsNotice", { label: matchingExistingItem.label })}
                          </p>
                          <Button
                            type="button"
                            variant="outline"
                            onClick={() => {
                              setTargetItemId(matchingExistingItem.id);
                              setReviewMode("existing");
                            }}
                          >
                            {t("suggestions.assignToExistingButton")}
                          </Button>
                        </div>
                      )}
                    </div>
                  )}
                </div>
              </RadioGroup>
            )}
            {selectedGroups.length > 0 && (
              <Button
                type="button"
                className="mt-6 w-full"
                disabled={
                  isReviewing ||
                  (reviewMode === "new"
                    ? !officialName.trim() || !!matchingExistingItem
                    : !availableItems.some((item) => item.id === targetItemId))
                }
                onClick={handleApprove}
              >
                {isReviewing ? t("suggestions.approvingButton") : t("suggestions.approveButton")}
              </Button>
            )}
          </CardContent>
        </Card>
      </div>
    </main>
  );
}
