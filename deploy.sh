#!/usr/bin/env bash
set -e

echo "============================================="
echo "🚀 Iniciando despliegue de Clínica en VPS"
echo "============================================="

# 1. Verificar si existe el archivo .env
if [ ! -f .env ]; then
    echo "⚠️  No se encontró el archivo .env. Creando uno basado en .env.prod.example..."
    cp .env.prod.example .env
    echo "📌 POR FAVOR EDITA EL ARCHIVO .env CON TUS CREDENCIALES ANTES DE CONTINUAR."
fi

# 1b. Generar JWT_SECRET_KEY si falta o está vacía (nunca se versiona ni se reutiliza entre entornos)
if ! grep -q '^JWT_SECRET_KEY=.\+' .env; then
    echo "🔑 Generando JWT_SECRET_KEY en .env..."
    sed '/^JWT_SECRET_KEY=/d' .env > .env.tmp && mv .env.tmp .env
    printf 'JWT_SECRET_KEY=%s\n' "$(openssl rand -base64 48)" >> .env
fi

# 2. Remover contenedores previos con conflicto de nombres si existen
echo "🧹 Limpiando contenedores antiguos..."
docker rm -f clinica-api clinica-web 2>/dev/null || true

# 3. Construir y levantar servicios con Compose de producción
echo "📦 Construyendo y levantando contenedores en segundo plano..."
docker compose -f compose.prod.yml up -d --build

# 3. Mostrar estado
echo ""
echo "✅ Despliegue completado con éxito."
echo "============================================="
echo "📊 Estado de los contenedores:"
docker compose -f compose.prod.yml ps
echo "============================================="
