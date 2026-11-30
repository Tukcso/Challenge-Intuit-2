<template>
  <div>
    <h2>Afiliados</h2>
    <p v-if="error" class="alert-error">{{ error }}</p>
    <table v-if="afiliados.length">
      <thead>
        <tr>
          <th>#</th>
          <th>Nombre</th>
          <th>DNI</th>
          <th>Email</th>
          <th>Teléfono</th>
          <th>Plan</th>
          <th>Cupo nutrición (año)</th>
          <th>Bloqueado</th>
          <th>Acciones</th>
        </tr>
      </thead>
      <tbody>
        <tr v-for="a in afiliados" :key="a.id">
          <td>{{ a.id }}</td>
          <td>{{ a.nombreCompleto }}</td>
          <td>{{ a.dni }}</td>
          <td>{{ a.email }}</td>
          <td>{{ a.telefono }}</td>
          <td>{{ a.plan }}</td>
          <td>{{ a.consultasUsadas }} / 6</td>
          <td>
            <span v-if="a.bloqueado" style="color: #d32f2f; font-weight: 600">Sí</span>
            <span v-else style="color: #388e3c">No</span>
          </td>
          <td>
            <button class="btn-danger" @click="eliminar(a)">Eliminar</button>
          </td>
        </tr>
      </tbody>
    </table>
    <p v-else>No hay afiliados registrados.</p>
  </div>
</template>

<script>
import { afiliadosApi, getErrorMessage } from '../services/api'

export default {
  name: 'AfiliadosList',
  data() {
    return {
      afiliados: [],
      error: ''
    }
  },
  async mounted() {
    try {
      const res = await afiliadosApi.getAll()
      this.afiliados = res.data
    } catch (err) {
      this.error = getErrorMessage(err)
    }
  },
  methods: {
    async eliminar(afiliado) {
      if (!confirm(`¿Seguro que deseás dar de baja a ${afiliado.nombreCompleto}?`)) return
      this.error = ''
      try {
        await afiliadosApi.delete(afiliado.id)
        this.afiliados = this.afiliados.filter(a => a.id !== afiliado.id)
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
  margin-bottom: 16px;
  border-radius: 6px;
  background: #fdecea;
  color: #b71c1c;
  font-size: 14px;
}
</style>