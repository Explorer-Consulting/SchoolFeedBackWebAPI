import { Button } from "@/components/ui/button";
import {
  Command,
  CommandInput,
  CommandItem,
  CommandList,
} from "@/components/ui/command";
import { Input } from "@/components/ui/input";
import { Label } from "@/components/ui/label";
import {
  Popover,
  PopoverContent,
  PopoverTrigger,
} from "@/components/ui/popover";
import { Check, ChevronDown } from "lucide-react";
import { useId, useState } from "react";
import { useTranslation } from "react-i18next";
import QuestionWrapper from "./QuestionWrapper";
import type { BaseQuestionProps } from "./types";

// Ignore case, extra spaces at the start and end, and accents when searching.
// For example, "Facultatea de Matematica" matches "Facultatea de Matematică și Informatică".
function normalizeSearch(text: string) {
  return text.trim().toLowerCase().normalize("NFD").replace(/\p{M}/gu, "");
}

export default function DropDown({
  q,
  index,
  value,
  onChange,
  isInvalid,
  description,
  readOnly,
  emptyPlaceholder,
  showQuestionLabel = true,
  placeholder,
  searchPlaceholder,
  forceOtherInput = false,
}: BaseQuestionProps & {
  emptyPlaceholder?: string;
  showQuestionLabel?: boolean;
  placeholder?: string;
  searchPlaceholder?: string;
  forceOtherInput?: boolean;
}) {
  const { t } = useTranslation();

  const resolvedEmptyPlaceholder =
    emptyPlaceholder ?? t("questions.dropdown.noOptions");

  const resolvedPlaceholder =
    placeholder ?? t("questions.dropdown.selectOption");

  const resolvedSearchPlaceholder =
    searchPlaceholder ?? t("questions.dropdown.searchOptions");

  const inputId = useId();
  const otherInputId = `${inputId}-other`;
  const descriptionId = `${inputId}-description`;

  const items = q.dropDownItems ?? [];
  const allowOther = Boolean(q.allowOther);
  const currentValue = typeof value === "string" ? value : "";
  const selectedItem = items.find((item) => item.id === currentValue);
  const savedOther = allowOther && !selectedItem ? currentValue : "";

  const [open, setOpen] = useState(false);
  const [search, setSearch] = useState("");
  const [otherDraft, setOtherDraft] = useState<string | null>(null);

  const searchText = normalizeSearch(search);
  const filteredItems = items.filter((item) =>
    normalizeSearch(item.label).includes(searchText),
  );

  const otherText = otherDraft ?? "";
  const canSuggest =
    allowOther &&
    (searchText.length > 0 || items.length === 0 || savedOther !== "");
  const hasOptions = items.length > 0 || allowOther;

  const handleOpenChange = (nextOpen: boolean) => {
    setOpen(nextOpen);
    setSearch("");
    setOtherDraft(null);
  };

  const selectAnswer = (answer: string) => {
    onChange(answer);
    handleOpenChange(false);
  };

  const applyOther = () => {
    const suggestion = otherText.trim();
    if (suggestion) selectAnswer(suggestion);
  };

  return (
    <QuestionWrapper isInvalid={isInvalid}>
      {showQuestionLabel && (
        <div className="flex flex-col gap-1">
          <Label
            htmlFor={forceOtherInput ? otherInputId : inputId}
            className="font-medium"
          >
            {index}. {q.text}
          </Label>

          {description && (
            <span id={descriptionId} className="text-sm text-muted-foreground">
              {description}
            </span>
          )}
        </div>
      )}
      {forceOtherInput ? (
        <Input
          id={otherInputId}
          value={currentValue}
          onChange={(event) => onChange(event.target.value)}
          placeholder={t("questions.dropdown.missingOptionPlaceholder")}
          disabled={readOnly}
          aria-invalid={isInvalid}
          className="w-full max-w-md"
        />
      ) : (
        <Popover open={open} onOpenChange={handleOpenChange}>
          <PopoverTrigger asChild>
            <Button
              id={inputId}
              type="button"
              variant="outline"
              disabled={readOnly || !hasOptions}
              aria-expanded={open}
              aria-invalid={isInvalid}
              aria-describedby={description ? descriptionId : undefined}
              className="w-full max-w-md justify-between font-normal"
            >
              <span className="truncate">
                {selectedItem?.label ||
                  (savedOther
                    ? t("questions.dropdown.otherValue", { value: savedOther })
                    : "") ||
                  (hasOptions ? resolvedPlaceholder : resolvedEmptyPlaceholder)}
              </span>
              <ChevronDown className="ml-2 h-4 w-4 shrink-0 opacity-50" />
            </Button>
          </PopoverTrigger>

          <PopoverContent
            align="start"
            className="w-[var(--radix-popover-trigger-width)] p-0"
            onInteractOutside={(event) => {
              const target = event.target;

              if (
                target instanceof Element &&
                target.closest("[data-language-switcher]")
              ) {
                event.preventDefault();
              }
            }}
          >
            <Command shouldFilter={false} label={q.text}>
              <CommandInput
                placeholder={resolvedSearchPlaceholder}
                value={search}
                onValueChange={setSearch}
              />

              <CommandList>
                {filteredItems.map((item) => (
                  <CommandItem
                    key={item.id}
                    value={item.id}
                    onSelect={() => selectAnswer(item.id)}
                  >
                    {item.label}
                    {selectedItem?.id === item.id && (
                      <Check className="ml-auto h-4 w-4" />
                    )}
                  </CommandItem>
                ))}

                {filteredItems.length === 0 && (
                  <p
                    role="status"
                    className="px-3 py-2 text-sm text-muted-foreground"
                  >
                    {t("questions.dropdown.noMatches")}
                  </p>
                )}
              </CommandList>
            </Command>

            {canSuggest && otherDraft === null && (
              <div className="border-t px-3 py-2">
                <button
                  type="button"
                  className="text-sm text-muted-foreground underline underline-offset-4 hover:text-foreground"
                  onClick={() => setOtherDraft(savedOther)}
                >
                  {savedOther
                    ? t("questions.dropdown.editSuggestion")
                    : t("questions.dropdown.cantFindOption")}
                </button>
              </div>
            )}

            {allowOther && otherDraft !== null && (
              <div className="space-y-2 border-t p-3">
                <Label htmlFor={otherInputId}>
                  {t("questions.dropdown.suggestOption")}
                </Label>
                <Input
                  id={otherInputId}
                  autoFocus
                  value={otherText}
                  placeholder={t("questions.dropdown.missingOptionPlaceholder")}
                  onChange={(event) => setOtherDraft(event.target.value)}
                  onKeyDown={(event) => {
                    if (
                      event.key === "Enter" &&
                      !event.nativeEvent.isComposing
                    ) {
                      event.preventDefault();
                      applyOther();
                    }
                  }}
                />
                <Button
                  type="button"
                  size="sm"
                  disabled={!otherText.trim()}
                  onClick={applyOther}
                >
                  {t("questions.dropdown.useAnswer")}
                </Button>
              </div>
            )}
          </PopoverContent>
        </Popover>
      )}
    </QuestionWrapper>
  );
}
