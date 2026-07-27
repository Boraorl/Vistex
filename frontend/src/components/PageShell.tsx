import { Reveal } from "@/components/Reveal";

type Props = {
  title: string;
  children: React.ReactNode;
  toolbar?: React.ReactNode;
  /** When false, skip scroll-reveal on the page header (e.g. News — content should paint immediately). */
  reveal?: boolean;
};

export function PageShell({ title, children, toolbar, reveal = true }: Props) {
  const head = (
    <>
      <h1 className="page__title">{title}</h1>
      {toolbar ? <div className="page__toolbar">{toolbar}</div> : null}
    </>
  );

  return (
    <main className="page">
      {reveal ? <Reveal className="page__head">{head}</Reveal> : <div className="page__head">{head}</div>}
      {children}
    </main>
  );
}
