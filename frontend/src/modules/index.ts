import { registerModule } from '../core/registry'
import { CustomersModule } from './customers/CustomersModule'
import { DemoModule } from './demo/DemoModule'

registerModule(CustomersModule)
registerModule(DemoModule)