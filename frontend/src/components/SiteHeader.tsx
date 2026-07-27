"use client";

import Link from "next/link";
import { useEffect, useState } from "react";
import { usePathname } from "next/navigation";
import { useGlobalSearch } from "@/components/GlobalSearchProvider";
import { ThemeToggle } from "@/components/ThemeToggle";
import { VistexLogo } from "@/components/VistexLogo";

const links = [
  { href: "/", label: "Home" },
  { href: "/portfolio", label: "Portfolio" },
  { href: "/forex", label: "Forex" },
  { href: "/bist", label: "BIST" },
  { href: "/currencies", label: "Currencies" },
  { href: "/crypto", label: "Crypto" },
  { href: "/commodities", label: "Commodities" },
  { href: "/news", label: "News" },
  { href: "/calendar", label: "Calendar" },
] as const;

export function SiteHeader() {
  const pathname = usePathname();
  const { openSearch } = useGlobalSearch();
  const isHome = pathname === "/";
  const [scrolled, setScrolled] = useState(false);

  useEffect(() => {
    if (!isHome) {
      setScrolled(false);
      return;
    }

    const onScroll = () => setScrolled(window.scrollY > 24);
    onScroll();
    window.addEventListener("scroll", onScroll, { passive: true });
    return () => window.removeEventListener("scroll", onScroll);
  }, [isHome]);

  const headerClass = [
    "site-header",
    isHome ? "site-header--home" : "",
    isHome && scrolled ? "site-header--scrolled" : "",
  ]
    .filter(Boolean)
    .join(" ");

  return (
    <header className={headerClass}>
      <div className="site-header__inner">
        <Link href="/" className="brand">
          <VistexLogo size={26} />
        </Link>

        <nav className="nav" aria-label="Main">
          {links.map((link) => {
            const active =
              link.href === "/"
                ? pathname === "/"
                : pathname.startsWith(link.href);

            return (
              <Link
                key={link.href}
                href={link.href}
                className={active ? "nav__link nav__link--active" : "nav__link"}
              >
                {link.label}
              </Link>
            );
          })}
        </nav>

        <button type="button" className="global-search__trigger" onClick={openSearch} aria-label="Search">
          <span aria-hidden>🔎</span>
          <kbd>⌘K</kbd>
        </button>

        <ThemeToggle />
      </div>
    </header>
  );
}
