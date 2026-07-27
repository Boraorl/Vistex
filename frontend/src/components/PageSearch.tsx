"use client";

type Props = {
  value: string;
  onChange: (value: string) => void;
  placeholder?: string;
};

export function PageSearch({
  value,
  onChange,
  placeholder = "Search…",
}: Props) {
  return (
    <label className="page-search">
      <span className="sr-only">Search</span>
      <input
        type="search"
        className="page-search__input"
        value={value}
        onChange={(e) => onChange(e.target.value)}
        placeholder={placeholder}
        autoComplete="off"
        spellCheck={false}
      />
    </label>
  );
}
