using Microsoft.EntityFrameworkCore;

namespace Shop.App.Data;

public static class DayTwoSchema
{
    // Дополняем схему первого дня без удаления импортированных справочников.
    public static Task Upgrade(AppDbContext db) => db.Database.ExecuteSqlRawAsync("""
        ALTER TABLE "IpAccessRecords" ADD COLUMN IF NOT EXISTS "GrantedAt" timestamptz NOT NULL DEFAULT now();
        CREATE TABLE IF NOT EXISTS cart_lines (
            owner_id uuid, sku text REFERENCES "Products"("Sku"),
            qty integer NOT NULL CHECK(qty BETWEEN 1 AND 9999), PRIMARY KEY(owner_id,sku));
        CREATE TABLE IF NOT EXISTS purchases (
            id serial PRIMARY KEY, owner_id uuid NOT NULL, ip text NOT NULL,
            created timestamptz NOT NULL DEFAULT now(), total numeric(18,2) NOT NULL,
            state text NOT NULL DEFAULT 'New' CHECK(state IN ('New','Paid','Cancelled')));
        CREATE TABLE IF NOT EXISTS purchase_lines (
            purchase_id integer REFERENCES purchases(id), sku text REFERENCES "Products"("Sku"),
            qty integer NOT NULL CHECK(qty>0), price numeric(18,2) NOT NULL, discount integer NOT NULL,
            PRIMARY KEY(purchase_id,sku));
        CREATE TABLE IF NOT EXISTS browser_sessions (
            id bigserial PRIMARY KEY, owner_id uuid UNIQUE NOT NULL,
            ip text NOT NULL, role_name text NOT NULL,
            first_seen timestamptz NOT NULL DEFAULT now(),
            last_seen timestamptz NOT NULL DEFAULT now());
        CREATE INDEX IF NOT EXISTS session_activity ON browser_sessions(last_seen DESC);
        CREATE TABLE IF NOT EXISTS audit (
            id bigserial PRIMARY KEY, created timestamptz NOT NULL DEFAULT now(), ip text NOT NULL,
            action text NOT NULL, status integer NOT NULL, role_name text NOT NULL);
        CREATE INDEX IF NOT EXISTS audit_ip ON audit(ip,id DESC);
        """);
}
