"use client";

import {
  useCallback,
  useEffect,
  useMemo,
  useRef,
  useState,
  type KeyboardEvent,
} from "react";

export type SymbolAutocompleteOption = {
  symbol: string;
  name: string;
};

type SymbolAutocompleteProps = {
  id?: string;
  options: SymbolAutocompleteOption[];
  value: string;
  onChange: (value: string) => void;
  onSelect?: (option: SymbolAutocompleteOption) => void;
  placeholder?: string;
  required?: boolean;
  maxResults?: number;
};

/**
 * Filters options the way a typeahead search is expected to behave: symbols whose
 * prefix matches the query rank first (so typing "AA" surfaces AAPL before something
 * like "BAAX"), followed by any remaining substring match against either the symbol
 * or the display name (so typing "gold" can find XAUUSD even though "GOLD" isn't the
 * symbol itself).
 */
function filterOptions(
  options: SymbolAutocompleteOption[],
  query: string,
  maxResults: number,
): SymbolAutocompleteOption[] {
  const q = query.trim().toUpperCase();
  if (!q) {
    return options.slice(0, maxResults);
  }

  const prefixMatches: SymbolAutocompleteOption[] = [];
  const substringMatches: SymbolAutocompleteOption[] = [];

  for (const option of options) {
    const symbolUpper = option.symbol.toUpperCase();
    if (symbolUpper.startsWith(q)) {
      prefixMatches.push(option);
      continue;
    }

    const nameUpper = option.name.toUpperCase();
    if (symbolUpper.includes(q) || nameUpper.includes(q)) {
      substringMatches.push(option);
    }
  }

  return [...prefixMatches, ...substringMatches].slice(0, maxResults);
}

export function SymbolAutocomplete({
  id,
  options,
  value,
  onChange,
  onSelect,
  placeholder,
  required,
  maxResults = 50,
}: SymbolAutocompleteProps) {
  const [open, setOpen] = useState(false);
  const [highlightedIndex, setHighlightedIndex] = useState(0);
  const containerRef = useRef<HTMLDivElement>(null);
  const listRef = useRef<HTMLUListElement>(null);

  const filtered = useMemo(
    () => filterOptions(options, value, maxResults),
    [options, value, maxResults],
  );

  // Close the dropdown on outside click, matching native <select>/<datalist> UX.
  useEffect(() => {
    if (!open) {
      return;
    }

    function handlePointerDown(event: MouseEvent) {
      if (!containerRef.current?.contains(event.target as Node)) {
        setOpen(false);
      }
    }

    document.addEventListener("mousedown", handlePointerDown);
    return () => document.removeEventListener("mousedown", handlePointerDown);
  }, [open]);

  useEffect(() => {
    setHighlightedIndex(0);
  }, [value, open]);

  useEffect(() => {
    if (!open) {
      return;
    }
    const activeItem = listRef.current?.children[highlightedIndex] as
      | HTMLElement
      | undefined;
    activeItem?.scrollIntoView({ block: "nearest" });
  }, [highlightedIndex, open]);

  const selectOption = useCallback(
    (option: SymbolAutocompleteOption) => {
      onChange(option.symbol);
      onSelect?.(option);
      setOpen(false);
    },
    [onChange, onSelect],
  );

  const handleKeyDown = useCallback(
    (event: KeyboardEvent<HTMLInputElement>) => {
      if (event.key === "ArrowDown") {
        event.preventDefault();
        setOpen(true);
        setHighlightedIndex((i) => Math.min(i + 1, filtered.length - 1));
        return;
      }

      if (event.key === "ArrowUp") {
        event.preventDefault();
        setOpen(true);
        setHighlightedIndex((i) => Math.max(i - 1, 0));
        return;
      }

      if (event.key === "Enter") {
        if (open && filtered.length > 0) {
          // Prevent this Enter from also submitting the parent <form>.
          event.preventDefault();
          selectOption(filtered[Math.min(highlightedIndex, filtered.length - 1)]);
        }
        return;
      }

      if (event.key === "Escape") {
        if (open) {
          event.preventDefault();
          setOpen(false);
        }
      }
    },
    [filtered, highlightedIndex, open, selectOption],
  );

  return (
    <div className="symbol-autocomplete" ref={containerRef}>
      <input
        id={id}
        type="text"
        role="combobox"
        aria-expanded={open}
        aria-autocomplete="list"
        aria-controls={id ? `${id}-listbox` : undefined}
        value={value}
        onChange={(e) => {
          onChange(e.target.value);
          setOpen(true);
        }}
        onFocus={() => setOpen(true)}
        onKeyDown={handleKeyDown}
        placeholder={placeholder}
        autoComplete="off"
        required={required}
      />
      {open && filtered.length > 0 ? (
        <ul
          className="symbol-autocomplete__list"
          id={id ? `${id}-listbox` : undefined}
          role="listbox"
          ref={listRef}
        >
          {filtered.map((option, index) => (
            <li
              key={option.symbol}
              role="option"
              aria-selected={index === highlightedIndex}
              className={
                index === highlightedIndex
                  ? "symbol-autocomplete__option symbol-autocomplete__option--active"
                  : "symbol-autocomplete__option"
              }
              onMouseDown={(e) => {
                // mousedown (not click) so this fires before the input's onBlur/outside-click logic.
                e.preventDefault();
                selectOption(option);
              }}
              onMouseEnter={() => setHighlightedIndex(index)}
            >
              <span className="symbol-autocomplete__symbol">{option.symbol}</span>
              <span className="symbol-autocomplete__name">{option.name}</span>
            </li>
          ))}
        </ul>
      ) : null}
      {open && value.trim() && filtered.length === 0 ? (
        <ul className="symbol-autocomplete__list">
          <li className="symbol-autocomplete__empty">No matching symbols</li>
        </ul>
      ) : null}
    </div>
  );
}
