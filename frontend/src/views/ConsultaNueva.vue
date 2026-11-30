<template>
  <div class="card" style="max-width: 560px">
    <h2>Nueva consulta</h2>

    <p v-if="error" class="alert-error">{{ error }}</p>

    <div v-if="esNutricion && form.afiliadoId" class="cupo-box">
      <template v-if="form.modalidad === 'Virtual'">
        <strong>Modalidad Virtual:</strong> Las consultas virtuales de nutrición no consumen el cupo presencial del plan.
      </template>
      <template v-else-if="cupo">
        <strong>Cupo nutrición presencial ({{ cupo.anio }}):</strong>
        {{ cupo.usadasEnElAnio }}/{{ cupo.limiteAnual }} usadas ({{ cupo.restantesEnElAnio }} restantes).
        <span v-if="cupo.mesEvaluado">
          — Mes {{ String(cupo.mesEvaluado).padStart(2, '0') }}/{{ cupo.anio }}:
          <strong>{{ cupo.usadasEnElMes >= cupo.limiteMensual ? 'sin cupo mensual' : 'disponible' }}</strong>.
        </span>
      </template>
    </div>

    <form @submit.prevent="guardar">
      <div class="form-group">
        <label>Afiliado</label>
        <select v-model="form.afiliadoId" required>
          <option value="">Seleccioná un afiliado</option>
          <option v-for="a in afiliados" :key="a.id" :value="a.id">
            {{ a.nombreCompleto }} — DNI {{ a.dni }}{{ a.bloqueado ? ' (Bloqueado)' : '' }}
          </option>
        </select>
      </div>
      <div class="form-group">
        <label>Profesional</label>
        <select v-model="form.profesionalId" required>
          <option value="">Seleccioná un profesional</option>
          <option v-for="p in profesionales" :key="p.id" :value="p.id">
            {{ p.nombreCompleto }} — {{ p.especialidad }}
          </option>
        </select>
      </div>
      <div class="form-group">
        <label>Modalidad</label>
        <select v-model="form.modalidad">
          <option value="Presencial">Presencial</option>
          <option value="Virtual">Virtual</option>
        </select>
      </div>
      <div class="form-group">
        <label>Fecha y hora</label>
        <input type="datetime-local" v-model="form.fechaHora" required />
      </div>
      <div class="form-group">
        <label>Motivo</label>
        <input type="text" v-model="form.motivo" placeholder="Motivo de la consulta" />
      </div>
      <button type="submit">Confirmar consulta</button>
    </form>
  </div>
</template>

<script>
import { consultasApi, afiliadosApi, profesionalesApi, getErrorMessage } from '../services/api'

export default {
  name: 'ConsultaNueva',
  data() {
    return {
      form: {
        afiliadoId: '',
        profesionalId: '',
        modalidad: 'Presencial',
        fechaHora: '',
        motivo: ''
      },
      afiliados: [],
      profesionales: [],
      cupo: null,
      error: ''
    }
  },
  computed: {
    profesionalSeleccionado() {
      return this.profesionales.find(p => p.id === Number(this.form.profesionalId)) || null
    },
    esNutricion() {
      const esp = (this.profesionalSeleccionado?.especialidad || '')
        .normalize('NFD')
        .replace(/[\u0300-\u036f]/g, '')
        .toLowerCase()
        .trim()
      return esp === 'nutricion'
    }
  },
  watch: {
    'form.afiliadoId'() { this.cargarCupo() },
    'form.profesionalId'() { this.cargarCupo() },
    'form.modalidad'() { this.cargarCupo() },
    'form.fechaHora'() { this.cargarCupo() }
  },
  async mounted() {
    try {
      const [aRes, pRes] = await Promise.all([afiliadosApi.getAll(), profesionalesApi.getAll()])
      this.afiliados = aRes.data
      this.profesionales = pRes.data
    } catch (err) {
      this.error = getErrorMessage(err)
    }
  },
  methods: {
    async cargarCupo() {
      this.cupo = null
      if (!this.form.afiliadoId || !this.esNutricion || this.form.modalidad !== 'Presencial') return

      let anio = new Date().getFullYear()
      let mes = undefined
      if (this.form.fechaHora) {
        const [y, m] = this.form.fechaHora.split('-').map(Number)
        if (y) anio = y
        if (m) mes = m
      }

      try {
        const res = await afiliadosApi.getCupoNutricion(Number(this.form.afiliadoId), anio, mes)
        this.cupo = res.data
      } catch {
        this.cupo = null
      }
    },
    async guardar() {
      this.error = ''
      if (!this.form.afiliadoId || !this.form.profesionalId || !this.form.fechaHora) {
        this.error = 'Completá afiliado, profesional y fecha/hora antes de confirmar.'
        return
      }

      try {
        await consultasApi.create({
          afiliadoId: Number(this.form.afiliadoId),
          profesionalId: Number(this.form.profesionalId),
          modalidad: this.form.modalidad,
          fechaHora: this.form.fechaHora,
          motivo: this.form.motivo
        })
        this.$router.push('/consultas')
      } catch (err) {
        this.error = getErrorMessage(err)
      }
    }
  }
}
</script>

<style scoped>
.alert-error {
  padding: 10px 14px;
  margin-bottom: 14px;
  border-radius: 6px;
  background: #fdecea;
  color: #b71c1c;
  font-size: 14px;
}
.cupo-box {
  padding: 10px 14px;
  margin-bottom: 16px;
  border-radius: 6px;
  background: #e8f0fe;
  color: #174ea6;
  font-size: 13px;
}
</style>