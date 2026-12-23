import { registerModule } from '../core/registry'
import { CustomersModule } from './customers/CustomersModule'
import { DemoModule } from './demo/DemoModule'
import { ProductsModule } from './products/ProductsModule'

registerModule(CustomersModule)
registerModule(DemoModule)
registerModule(ProductsModule)